<#
.SYNOPSIS
    End-to-end smoke test of the FocusPoints API against a live host.

.DESCRIPTION
    Exits with code 1 at the first failure.

    Local (LocalDev):  scripts/smoke-api.ps1
    Cloud (EntraId):   scripts/smoke-api.ps1 -BaseUrl https://<func>.azurewebsites.net/api -Token <test-token>
#>
param(
    [string] $BaseUrl = 'http://localhost:7071/api',
    [string] $Token
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http

$script:Http = New-Object System.Net.Http.HttpClient
$script:Http.Timeout = [TimeSpan]::FromSeconds(30)
$script:Passed = 0

function Invoke-Api {
    param(
        [string] $Method,
        [string] $Path,
        [object] $Body,
        [string] $AuthToken
    )

    $request = New-Object System.Net.Http.HttpRequestMessage ([System.Net.Http.HttpMethod]::new($Method)), "$BaseUrl$Path"
    if ($AuthToken) {
        $request.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue 'Bearer', $AuthToken
    }

    if ($null -ne $Body) {
        $json = $Body | ConvertTo-Json -Depth 8 -Compress
        $request.Content = New-Object System.Net.Http.StringContent $json, ([Text.Encoding]::UTF8), 'application/json'
    }

    try {
        $response = $script:Http.SendAsync($request).GetAwaiter().GetResult()
    }
    catch {
        Fail "$Method $Path could not reach the API: $($_.Exception.Message)"
    }

    $text = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    $parsed = $null
    if ($text) {
        $parsed = $text | ConvertFrom-Json
    }

    [pscustomobject]@{ Status = [int]$response.StatusCode; Json = $parsed; Text = $text }
}

function Fail {
    param([string] $Message)

    Write-Host "FAIL: $Message" -ForegroundColor Red
    exit 1
}

function Assert-That {
    param(
        [bool] $Condition,
        [string] $Message
    )

    if (-not $Condition) {
        Fail $Message
    }

    $script:Passed++
    Write-Host "  ok: $Message" -ForegroundColor Green
}

function Assert-Status {
    param(
        [object] $Response,
        [int] $Expected,
        [string] $Message
    )

    if ($Response.Status -ne $Expected) {
        Fail "$Message (expected $Expected, got $($Response.Status): $($Response.Text))"
    }

    $script:Passed++
    Write-Host "  ok: $Message" -ForegroundColor Green
}

function Assert-Error {
    param(
        [object] $Response,
        [int] $Status,
        [string] $Code
    )

    Assert-Status $Response $Status "HTTP $Status"
    Assert-That ($Response.Json.errorCode -eq $Code) "error code $Code"
}

function Login {
    param([string] $Email)

    $response = Invoke-Api POST '/dev/login' @{ email = $Email }
    Assert-Status $response 200 "POST /dev/login ($Email)"
    Assert-That ([bool]$response.Json.token) 'token issued'
    $response.Json.token
}

Write-Host "1. GET /health ($BaseUrl)"
$health = Invoke-Api GET '/health'
Assert-Status $health 200 'GET /health'
Assert-That ($health.Json.status -eq 'ok') "status ok"
Assert-That ($health.Json.storageStatus -eq 'ok') "storage $($health.Json.storage) is ok"

Write-Host '2. Authentication'
$anonymous = Invoke-Api GET '/state'
Assert-Error $anonymous 401 'UNAUTHENTICATED'
$isLocal = -not $Token
if ($isLocal) {
    $Token = Login "smoke-$([guid]::NewGuid().ToString('N'))@focuspoints.local"
}
else {
    Assert-Status (Invoke-Api POST '/dev/login' @{ email = 'x@y.z' }) 404 '/dev/login is disabled in the cloud'
}

Write-Host '3. GET /state'
$state = Invoke-Api GET '/state' -AuthToken $Token
Assert-Status $state 200 'GET /state'
$balance = [int]$state.Json.profile.currentPoints
if ($isLocal) {
    Assert-That ($balance -eq 0) 'new user starts with 0 points'
}
if ($balance -lt 0) {
    Fail "test account has point debt ($balance); purchases cannot be verified"
}

Write-Host '4. Manual task, 20 points'
$manual = Invoke-Api POST '/tasks' @{ title = 'Smoke manual'; allocationMode = 'Manual'; pointsReward = 20 } $Token
Assert-Status $manual 201 'POST /tasks'
$manualId = ($manual.Json.state.tasks | Where-Object { $_.title -eq 'Smoke manual' } | Select-Object -First 1).id
$done = Invoke-Api POST "/tasks/$manualId/complete" -AuthToken $Token
Assert-Status $done 200 'complete task'
$balance += 20
Assert-That ($done.Json.state.profile.currentPoints -eq $balance) "balance is $balance"
Assert-Error (Invoke-Api POST "/tasks/$manualId/complete" -AuthToken $Token) 409 'TASK_ALREADY_COMPLETED'

Write-Host '5. TimeBased task, 30 min'
$timed = Invoke-Api POST '/tasks' @{ title = 'Smoke timed'; allocationMode = 'TimeBased'; estimatedMinutes = 30 } $Token
Assert-Status $timed 201 'POST /tasks'
$timedTask = $timed.Json.state.tasks | Where-Object { $_.title -eq 'Smoke timed' } | Select-Object -First 1
Assert-That ($timedTask.pointsReward -eq 20) '30 min is worth 20 points'
$done = Invoke-Api POST "/tasks/$($timedTask.id)/complete" -AuthToken $Token
$balance += 20
Assert-That ($done.Json.state.profile.currentPoints -eq $balance) "balance is $balance"

Write-Host '6. POST /tasks/estimate'
$estimate = Invoke-Api POST '/tasks/estimate' @{ title = 'Przygotowac raport kwartalny'; splitIntoSubtasks = $true } $Token
Assert-Status $estimate 200 'POST /tasks/estimate'
$steps = @($estimate.Json.suggestedSubtasks).Count
Assert-That ($steps -ge 3 -and $steps -le 6) "$steps subtasks suggested"
Assert-That ($estimate.Json.suggestedPoints % 2 -eq 0) 'points are even'

Write-Host '7. Project with 2 subtasks'
$project = Invoke-Api POST '/tasks' @{
    title          = 'Smoke project'
    allocationMode = 'Manual'
    subtasks       = @(
        @{ title = 'A'; pointsReward = 10 },
        @{ title = 'B'; pointsReward = 20 }
    )
} $Token
Assert-Status $project 201 'POST /tasks (project)'
$projectTask = $project.Json.state.tasks | Where-Object { $_.title -eq 'Smoke project' } | Select-Object -First 1
Assert-That ($projectTask.completionBonusPoints -eq 8) 'bonus is 8 points'
$first = Invoke-Api POST "/tasks/$($projectTask.id)/subtasks/$($projectTask.subtasks[0].id)/complete" -AuthToken $Token
Assert-Status $first 200 'complete first subtask'
$last = Invoke-Api POST "/tasks/$($projectTask.id)/subtasks/$($projectTask.subtasks[1].id)/complete" -AuthToken $Token
Assert-Status $last 200 'complete last subtask'
$balance += 38
Assert-That ($last.Json.state.profile.currentPoints -eq $balance) "balance is $balance (30 + 8 bonus)"

Write-Host '8. Target example.com, 5 min unlock'
$target = Invoke-Api POST '/targets' @{ name = 'Smoke target'; domains = @('https://www.Example.com/path') } $Token
Assert-Status $target 201 'POST /targets'
$targetDoc = $target.Json.state.blockedTargets | Where-Object { $_.name -eq 'Smoke target' } | Select-Object -First 1
Assert-That ($targetDoc.domains[0] -eq 'example.com') 'domain is normalized'
$purchase = Invoke-Api POST '/unlocks/purchase' @{ targetId = $targetDoc.id; minutes = 5 } $Token
Assert-Status $purchase 200 'POST /unlocks/purchase'
$balance -= 10
Assert-That ($purchase.Json.state.profile.currentPoints -eq $balance) "balance is $balance"
Assert-That (@($purchase.Json.state.activeUnlocks | Where-Object { $_.targetId -eq $targetDoc.id }).Count -eq 1) 'session is active'

Write-Host '9. Purchase above balance'
$tooMuch = 120
if ($balance -lt ($tooMuch * 2)) {
    Assert-Error (Invoke-Api POST '/unlocks/purchase' @{ targetId = $targetDoc.id; minutes = $tooMuch } $Token) 409 'INSUFFICIENT_POINTS'
}

Write-Host '10. GET /history'
$history = Invoke-Api GET '/history?days=1' -AuthToken $Token
Assert-Status $history 200 'GET /history'
$types = @($history.Json.entries | ForEach-Object { $_.type })
foreach ($type in 'TaskCompleted', 'SubtaskCompleted', 'ProjectBonus', 'UnlockPurchased') {
    Assert-That ($types -contains $type) "history contains $type"
}

Write-Host '11. Data isolation'
if ($isLocal) {
    $other = Login "smoke-$([guid]::NewGuid().ToString('N'))@focuspoints.local"
    $otherState = Invoke-Api GET '/state' -AuthToken $other
    Assert-Status $otherState 200 'GET /state (second user)'
    Assert-That (@($otherState.Json.tasks).Count -eq 0) 'second user sees no tasks'
    Assert-That ($otherState.Json.profile.currentPoints -eq 0) 'second user has 0 points'
    Assert-Error (Invoke-Api POST "/tasks/$manualId/complete" -AuthToken $other) 404 'TASK_NOT_FOUND'
}
else {
    Write-Host '  skipped: needs a second cloud account'
}

Write-Host '12. POST /negotiate'
$negotiate = Invoke-Api POST '/negotiate' -AuthToken $Token
Assert-Status $negotiate 200 'POST /negotiate'
Assert-That ($negotiate.Json.enabled -eq $health.Json.realtimeEnabled) 'matches /health realtimeEnabled'

Write-Host "PASS: $($script:Passed) checks" -ForegroundColor Green
exit 0
