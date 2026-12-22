# SunTheme scheduled runner (generated per installation; ASCII only).
# Windows Task Scheduler runs this briefly at the planned moments. It exits immediately
# after updating the current user's light/dark values. It is not a background process.

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$Mode = '__MODE__'
$Latitude = __LAT__
$Longitude = __LON__
$LightStart = __START__
$LightEnd = __END__
$TaskName = '__TASKNAME__'

$ThemeKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
$StateKey = 'HKCU:\Software\SunTheme'

function Get-Rad([double]$degrees) { return $degrees * [Math]::PI / 180.0 }
function Get-Deg([double]$radians) { return $radians * 180.0 / [Math]::PI }
function Get-Norm([double]$degrees) {
    $r = $degrees % 360.0
    if ($r -lt 0) { $r += 360.0 }
    return $r
}

function Get-SolarDay([datetime]$date) {
    $day = $date.Date
    $localNoon = [DateTime]::SpecifyKind($day.AddHours(12), [DateTimeKind]::Unspecified)
    $utcNoon = [TimeZoneInfo]::ConvertTimeToUtc($localNoon, [TimeZoneInfo]::Local)
    $jd = $utcNoon.ToOADate() + 2415018.5
    $t = ($jd - 2451545.0) / 36525.0

    $l0 = Get-Norm (280.46646 + $t * (36000.76983 + $t * 0.0003032))
    $m = 357.52911 + $t * (35999.05029 - 0.0001537 * $t)
    $mRad = Get-Rad (Get-Norm $m)
    $l0Rad = Get-Rad $l0
    $ecc = 0.016708634 - $t * (0.000042037 + 0.0000001267 * $t)
    $c = [Math]::Sin($mRad) * (1.914602 - $t * (0.004817 + 0.000014 * $t)) +
         [Math]::Sin(2 * $mRad) * (0.019993 - 0.000101 * $t) +
         [Math]::Sin(3 * $mRad) * 0.000289
    $trueLong = $l0 + $c
    $omega = 125.04 - 1934.136 * $t
    $appLong = $trueLong - 0.00569 - 0.00478 * [Math]::Sin((Get-Rad $omega))
    $meanObliq = 23.0 + (26.0 + (21.448 - $t * (46.815 + $t * (0.00059 - $t * 0.001813))) / 60.0) / 60.0
    $obliq = $meanObliq + 0.00256 * [Math]::Cos((Get-Rad $omega))
    $decl = Get-Deg ([Math]::Asin([Math]::Sin((Get-Rad $obliq)) * [Math]::Sin((Get-Rad $appLong))))

    $y = [Math]::Tan((Get-Rad ($obliq / 2.0)))
    $y = $y * $y
    $eqTime = 4.0 * (Get-Deg (
        $y * [Math]::Sin(2 * $l0Rad) -
        2 * $ecc * [Math]::Sin($mRad) +
        4 * $ecc * $y * [Math]::Sin($mRad) * [Math]::Cos(2 * $l0Rad) -
        0.5 * $y * $y * [Math]::Sin(4 * $l0Rad) -
        1.25 * $ecc * $ecc * [Math]::Sin(2 * $mRad)))

    $latRad = Get-Rad $Latitude
    $declRad = Get-Rad $decl
    $cosH = ([Math]::Cos((Get-Rad 90.833)) / ([Math]::Cos($latRad) * [Math]::Cos($declRad))) -
            ([Math]::Tan($latRad) * [Math]::Tan($declRad))
    $zoneMinutes = [TimeZoneInfo]::Local.GetUtcOffset($localNoon).TotalMinutes
    $solarNoonMin = 720.0 - 4.0 * $Longitude - $eqTime + $zoneMinutes

    if ([double]::IsNaN($cosH) -or $cosH -ge 1.0) {
        return [pscustomobject]@{ Date = $day; SolarNoon = $day.AddMinutes($solarNoonMin); Sunrise = $null; Sunset = $null; PolarDay = $false; PolarNight = $true }
    }
    if ($cosH -le -1.0) {
        return [pscustomobject]@{ Date = $day; SolarNoon = $day.AddMinutes($solarNoonMin); Sunrise = $null; Sunset = $null; PolarDay = $true; PolarNight = $false }
    }
    $ha = Get-Deg ([Math]::Acos($cosH))
    return [pscustomobject]@{
        Date = $day
        SolarNoon = $day.AddMinutes($solarNoonMin)
        Sunrise = $day.AddMinutes($solarNoonMin - 4.0 * $ha)
        Sunset = $day.AddMinutes($solarNoonMin + 4.0 * $ha)
        PolarDay = $false
        PolarNight = $false
    }
}

function Get-SolarDecision([datetime]$now) {
    # The one second guard keeps a trigger fired at the exact boundary on the new side.
    $when = $now.AddSeconds(1)
    $today = Get-SolarDay $when.Date
    if ($today.PolarDay) {
        return [pscustomobject]@{ Light = $true; Next = $when.Date.AddDays(1) }
    }
    if ($today.PolarNight) {
        return [pscustomobject]@{ Light = $false; Next = $when.Date.AddDays(1) }
    }
    if ($when -lt $today.Sunrise) {
        return [pscustomobject]@{ Light = $false; Next = $today.Sunrise }
    }
    if ($when -lt $today.Sunset) {
        return [pscustomobject]@{ Light = $true; Next = $today.Sunset }
    }
    $tomorrow = Get-SolarDay ($when.Date.AddDays(1))
    if ($tomorrow.Sunrise -and $tomorrow.Sunset) {
        return [pscustomobject]@{ Light = $false; Next = $tomorrow.Sunrise }
    }
    # Near a polar transition: re-check at local midnight instead of using a missing boundary.
    return [pscustomobject]@{ Light = $false; Next = $when.Date.AddDays(1) }
}

function Get-CustomDecision([datetime]$now) {
    $minutes = $now.Hour * 60 + $now.Minute
    if ($LightStart -lt $LightEnd) {
        $light = ($minutes -ge $LightStart -and $minutes -lt $LightEnd)
    } elseif ($LightStart -gt $LightEnd) {
        $light = ($minutes -ge $LightStart -or $minutes -lt $LightEnd)
    } else {
        $light = $false
    }
    $candidates = @()
    foreach ($day in @($now.Date, $now.Date.AddDays(1))) {
        foreach ($m in @($LightStart, $LightEnd)) {
            $candidate = $day.AddMinutes($m)
            if ($candidate -gt $now) { $candidates += $candidate }
        }
    }
    $next = $candidates | Sort-Object | Select-Object -First 1
    return [pscustomobject]@{ Light = $light; Next = $next }
}

function Set-Theme([bool]$light) {
    if (-not (Test-Path -LiteralPath $ThemeKey)) { New-Item -Path $ThemeKey -Force | Out-Null }
    $props = Get-ItemProperty -Path $ThemeKey -ErrorAction SilentlyContinue
    $want = if ($light) { 1 } else { 0 }
    $apps = if ($null -eq $props -or $null -eq $props.AppsUseLightTheme) { 1 } else { [int]$props.AppsUseLightTheme }
    $system = if ($null -eq $props -or $null -eq $props.SystemUsesLightTheme) { 1 } else { [int]$props.SystemUsesLightTheme }
    if ($apps -eq $want -and $system -eq $want) { return }

    Set-ItemProperty -LiteralPath $ThemeKey -Name 'AppsUseLightTheme' -Value $want -Type DWord
    Set-ItemProperty -LiteralPath $ThemeKey -Name 'SystemUsesLightTheme' -Value $want -Type DWord
    Add-Type -Namespace SunThemeNative -Name User32 -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, string lParam, uint flags, uint timeout, out IntPtr result);
'@
    $result = [IntPtr]::Zero
    [void][SunThemeNative.User32]::SendMessageTimeout([IntPtr]0xffff, 0x001A, [IntPtr]::Zero, 'ImmersiveColorSet', 2, 1500, [ref]$result)
}

function Set-SolarNext([datetime]$next) {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent().Name
    $timeTrigger = New-ScheduledTaskTrigger -Once -At $next
    $logonTrigger = New-ScheduledTaskTrigger -AtLogOn -User $identity
    Set-ScheduledTask -TaskName $TaskName -Trigger @($timeTrigger, $logonTrigger) | Out-Null
}

function Update-State([string]$result, [datetime]$next) {
    if (-not (Test-Path -LiteralPath $StateKey)) { New-Item -Path $StateKey -Force | Out-Null }
    Set-ItemProperty -LiteralPath $StateKey -Name 'LastRun' -Value ((Get-Date).ToString('yyyy-MM-dd HH:mm:ss zzz')) -Type String
    Set-ItemProperty -LiteralPath $StateKey -Name 'LastResult' -Value $result -Type String
    if ($null -ne $next) {
        Set-ItemProperty -LiteralPath $StateKey -Name 'NextRun' -Value ($next.ToString('yyyy-MM-dd HH:mm:ss zzz')) -Type String
    }
}

$exitCode = 0
try {
    $now = Get-Date
    if ($Mode -eq 'Solar') {
        $decision = Get-SolarDecision $now
        Set-Theme ([bool]$decision.Light)
        Set-SolarNext $decision.Next
        Update-State 'OK' $decision.Next
    } elseif ($Mode -eq 'Custom') {
        $decision = Get-CustomDecision $now
        Set-Theme ([bool]$decision.Light)
        Update-State 'OK' $decision.Next
    } else {
        throw "Unknown SunTheme mode: $Mode"
    }
} catch {
    $exitCode = 1
    try {
        if (-not (Test-Path -LiteralPath $StateKey)) { New-Item -Path $StateKey -Force | Out-Null }
        Set-ItemProperty -LiteralPath $StateKey -Name 'LastRun' -Value ((Get-Date).ToString('yyyy-MM-dd HH:mm:ss zzz')) -Type String
        Set-ItemProperty -LiteralPath $StateKey -Name 'LastResult' -Value 'ERROR' -Type String
        $message = $_.Exception.Message
        if ($message.Length -gt 500) { $message = $message.Substring(0, 500) }
        Set-ItemProperty -LiteralPath $StateKey -Name 'LastError' -Value $message -Type String
    } catch { }
}
exit $exitCode
