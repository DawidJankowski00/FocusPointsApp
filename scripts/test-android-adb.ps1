<#
.SYNOPSIS
    Installs FocusPoints on a running emulator or a connected phone and checks that it starts.

.DESCRIPTION
    Exits with code 1 at the first failure. Enabling the accessibility service through adb works
    on an emulator; a phone may require doing it by hand (docs/testing/ANDROID-CHECKLIST.md).
    Do not run "adb shell pm clear" on a Debug build: it deletes the assemblies deployed by
    Fast Deployment, and the app then aborts at startup until it is reinstalled.
#>
param(
    [string] $AdbPath = 'C:\Program Files (x86)\Android\android-sdk\platform-tools\adb.exe'
)

$ErrorActionPreference = 'Stop'
$package = 'com.focuspoints.mobile'
$service = "$package/$package.AppBlockerAccessibilityService"
$project = Join-Path $PSScriptRoot '..\src\FocusPoints.Mobile\FocusPoints.Mobile.csproj'

function Fail {
    param([string] $Message)

    Write-Host "FAIL: $Message" -ForegroundColor Red
    exit 1
}

function Pass {
    param([string] $Message)

    Write-Host "  ok: $Message" -ForegroundColor Green
}

function Adb {
    # adb writes information to stderr: the exit code decides the result.
    $ErrorActionPreference = 'Continue'
    $output = & $AdbPath @args 2>&1
    if ($LASTEXITCODE -ne 0) {
        Fail "adb $($args -join ' '): $output"
    }

    $output
}

Write-Host '1. Device'
$devices = Adb devices | Select-Object -Skip 1 | Where-Object { $_ -match '\tdevice$' }
if (-not $devices) {
    Fail 'No device: start the emulator or connect a phone with USB debugging.'
}
Pass "connected: $(@($devices).Count)"

Write-Host '2. Port forwarding'
Adb reverse tcp:7071 tcp:7071 | Out-Null
Pass 'adb reverse tcp:7071 tcp:7071'

Write-Host '3. Build and install'
dotnet build $project -t:Install -f net10.0-android -v q -nologo
if ($LASTEXITCODE -ne 0) {
    Fail 'Build or installation failed.'
}
Pass 'installed'

Write-Host '4. Accessibility service'
Adb shell settings put secure enabled_accessibility_services $service | Out-Null
Adb shell settings put secure accessibility_enabled 1 | Out-Null
$enabled = Adb shell settings get secure enabled_accessibility_services
if ("$enabled" -notmatch [regex]::Escape($service)) {
    Fail 'The accessibility service could not be enabled through adb; enable it by hand.'
}
Pass 'enabled'

Write-Host '5. Start'
Adb logcat -b all -c | Out-Null
Adb shell am force-stop $package | Out-Null
Adb shell monkey -p $package 1 | Out-Null
Start-Sleep -Seconds 8

$top = (Adb shell dumpsys activity activities | Select-String 'topResumedActivity' | Select-Object -First 1).ToString()
if ($top -notmatch [regex]::Escape($package)) {
    Fail "The app is not in the foreground: $top"
}
Pass 'app is in the foreground'

$crashes = Adb logcat -d -b crash | Select-String ([regex]::Escape($package))
if ($crashes) {
    Fail "Crash in logcat: $($crashes | Select-Object -First 3)"
}
Pass 'no crash in logcat'

Write-Host 'PASS' -ForegroundColor Green
exit 0
