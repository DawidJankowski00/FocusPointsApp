<#
.SYNOPSIS
    Installs FocusPoints on a running emulator or a connected phone and checks that it starts.

.DESCRIPTION
    Exits with code 1 at the first failure. The accessibility service is enabled through adb only
    on an emulator; on a phone do it by hand (docs/testing/ANDROID-CHECKLIST.md).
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
if (@($devices).Count -gt 1) {
    Fail 'More than one device: leave only the one you want to test.'
}
$serial = (@($devices)[0] -split '\t')[0]
$isEmulator = $serial -like 'emulator-*'
Pass "connected: $serial"

Write-Host '2. Port forwarding'
Adb reverse tcp:7071 tcp:7071 | Out-Null
Pass 'adb reverse tcp:7071 tcp:7071'

Write-Host '3. Build and install'
$abi = "$(Adb shell getprop ro.product.cpu.abi)".Trim()
$runtimeIdentifier = @{
    'arm64-v8a'   = 'android-arm64'
    'armeabi-v7a' = 'android-arm'
    'x86_64'      = 'android-x64'
    'x86'         = 'android-x86'
}[$abi]
if (-not $runtimeIdentifier) {
    Fail "Unknown CPU type: $abi"
}

# An explicit runtime identifier keeps emulator and phone builds apart, so a stale APK is never reused.
# Embedded assemblies: Fast Deployment rewrites files after the update, and a service restarted by the system crashes on them (Bus error).
dotnet build $project -t:Install -f net10.0-android "-p:RuntimeIdentifier=$runtimeIdentifier" -p:EmbedAssembliesIntoApk=true -v q -nologo
if ($LASTEXITCODE -ne 0) {
    Fail 'Build or installation failed.'
}
Pass "installed for $abi"

Write-Host '4. Accessibility service'
$enabled = "$(Adb shell settings get secure enabled_accessibility_services)".Trim()
if ($enabled -match [regex]::Escape($service)) {
    Pass 'already enabled'
}
elseif ($isEmulator) {
    # Overwrites the list: acceptable only on a test emulator.
    Adb shell settings put secure enabled_accessibility_services $service | Out-Null
    Adb shell settings put secure accessibility_enabled 1 | Out-Null
    Pass 'enabled on the emulator'
}
else {
    # A phone's accessibility settings belong to its owner, and other services may be on that list.
    Write-Host '  todo: enable FocusPoints by hand in Settings > Accessibility (docs/testing/ANDROID-CHECKLIST.md).' -ForegroundColor Yellow
}

Write-Host '5. Start'
Adb logcat -b crash -c | Out-Null
# No force-stop: Android then removes the app from the enabled accessibility services.
Adb shell monkey -p $package 1 | Out-Null
Start-Sleep -Seconds 8

$top = "$(Adb shell dumpsys window | Select-String 'mFocusedApp' | Select-Object -First 1)"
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
