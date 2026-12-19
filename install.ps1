# CMF Buds Control installer. Windows 10/11, no admin rights needed.
# Install:   irm https://raw.githubusercontent.com/FizzyGS/cmf-buds-control/main/install.ps1 | iex
# Uninstall: Start menu > CMF Buds Control > Uninstall
param([switch]$Uninstall)
$ErrorActionPreference = 'Stop'

# Started from the web: download the repo, then run the installer inside it
if (-not $PSScriptRoot) {
  $tmp = Join-Path $env:TEMP "cmf-buds-control-$([guid]::NewGuid().ToString('N'))"
  New-Item -ItemType Directory $tmp | Out-Null
  [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
  Write-Host 'Downloading...'
  Invoke-WebRequest 'https://github.com/FizzyGS/cmf-buds-control/archive/refs/heads/main.zip' -OutFile "$tmp\repo.zip" -UseBasicParsing
  Expand-Archive "$tmp\repo.zip" $tmp
  & powershell -NoProfile -ExecutionPolicy Bypass -File "$tmp\cmf-buds-control-main\install.ps1"
  Remove-Item $tmp -Recurse -Force
  return
}

$Dir     = "$env:LOCALAPPDATA\Programs\CmfBudsControl"
$Exe     = "$Dir\CmfBuds.exe"
$RunKey  = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$shell   = New-Object -ComObject WScript.Shell
$menu    = Join-Path ([Environment]::GetFolderPath('Programs')) 'CMF Buds Control'
$desktop = [Environment]::GetFolderPath('Desktop')

# Paired Bluetooth headphones and speakers (A2DP sinks)
function Find-BluetoothAudio {
  $seen = @{}
  foreach ($d in Get-PnpDevice -ErrorAction SilentlyContinue | Where-Object InstanceId -like 'BTHENUM\{0000110B*') {
    $address = [regex]::Match($d.InstanceId, '&([0-9A-Fa-f]{12})_').Groups[1].Value
    if (-not $address -or $address -eq '000000000000' -or $seen[$address]) { continue }
    $seen[$address] = $true
    $name = @(Get-PnpDevice -InstanceId "BTHENUM\DEV_$address*" -ErrorAction SilentlyContinue)[0].FriendlyName
    if ($name) { [pscustomobject]@{ Name = ($name -replace '[\\/:*?"<>|]', '').Trim(); Address = $address } }
  }
}

# Which ones get a shortcut. Asks only when there is more than one.
function Select-Headphones($Found) {
  $Found = @($Found | Where-Object { $_ })
  if ($Found.Count -lt 2 -or $env:CI) { return $Found }
  Write-Host ''
  Write-Host 'Which of these are your CMF Buds Pro 2?'
  for ($i = 0; $i -lt $Found.Count; $i++) { Write-Host "  $($i + 1). $($Found[$i].Name)" }
  while ($true) {
    $answer = "$(Read-Host 'Type a number (or several, like 1,3). Press Enter for all of them')".Trim()
    if (-not $answer) { return $Found }
    $numbers = @($answer -split '[,\s]+' | Where-Object { $_ })
    if (-not ($numbers | Where-Object { $_ -notmatch '^\d{1,3}$' -or [int]$_ -lt 1 -or [int]$_ -gt $Found.Count })) {
      return $numbers | Select-Object -Unique | ForEach-Object { $Found[[int]$_ - 1] }
    }
    Write-Host "Please use numbers from 1 to $($Found.Count)."
  }
}

function Test-Ours([string]$Path) { $s = $shell.CreateShortcut($Path); "$($s.TargetPath) $($s.Arguments)".Contains("$Dir\") }

function Add-Shortcut([string]$Folder, [string]$Name, [string]$Target, [string]$Arguments, [string]$Icon) {
  $path = Join-Path $Folder "$Name.lnk"
  if ((Test-Path -LiteralPath $path) -and -not (Test-Ours $path)) { Write-Host "  (kept your own shortcut called $Name)"; return }
  $s = $shell.CreateShortcut($path)
  $s.TargetPath = $Target; $s.Arguments = $Arguments; $s.IconLocation = $Icon
  $s.Save()
}

# The .exe is locked while its tray icon is running
function Stop-Running {
  $running = @(Get-Process CmfBuds -ErrorAction SilentlyContinue | Where-Object Path -eq $Exe)
  if ($running) { $running | Stop-Process -Force; $running | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue }
}

function Remove-Shortcuts {
  Get-ChildItem $desktop -Filter *.lnk | Where-Object { Test-Ours $_.FullName } | Remove-Item
  if (Test-Path $menu) { Remove-Item $menu -Recurse -Force }
}

if ($Uninstall) {
  Write-Host 'Removing CMF Buds Control...'
  Set-Location $env:TEMP
  Stop-Running
  Remove-Shortcuts
  # "Start with Windows" entries
  $run = Get-Item $RunKey -ErrorAction SilentlyContinue
  if ($run) { foreach ($n in $run.GetValueNames()) { if ("$($run.GetValue($n))".Contains("$Dir\")) { Remove-ItemProperty $RunKey -Name $n } } }
  if (Test-Path $Dir) { Remove-Item $Dir -Recurse -Force }
  Write-Host 'Done.' -ForegroundColor Green
  if (-not $env:CI) { Start-Sleep -Seconds 3 }
  return
}

$paired = @(Find-BluetoothAudio)
$found = @($paired | Where-Object Name -match 'CMF Buds Pro 2')
if (-not $found) { $found = $paired }   # maybe renamed in Windows: let the user pick
if (-not $found -and -not $env:CI) {
  Write-Host 'No paired CMF Buds Pro 2 found.' -ForegroundColor Yellow
  Write-Host 'Pair them in Settings > Bluetooth & devices first, then run this again.'
  return
}
$chosen = @(Select-Headphones $found)

Write-Host 'Installing CMF Buds Control...'
Stop-Running
New-Item -ItemType Directory -Force $Dir | Out-Null
Copy-Item "$PSScriptRoot\app\*", "$PSScriptRoot\install.ps1" $Dir -Force
# Built from the source here, so nobody has to trust a ready-made .exe
$csc = "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$result = & $csc /nologo /target:winexe /optimize /codepage:65001 "/win32icon:$Dir\icon.ico" "/resource:$Dir\tray.png,tray.png" "/resource:$Dir\tray-low.png,tray-low.png" "/out:$Exe" "$Dir\CmfBuds.cs" "$Dir\BudsLink.cs" "$Dir\BudsWindow.cs" "$Dir\BudsSettings.cs" "$Dir\BudsTray.cs"
if ($LASTEXITCODE) { throw "Could not build CmfBuds: $result" }

# Running the installer again replaces the earlier choice
Remove-Shortcuts
New-Item -ItemType Directory -Force $menu | Out-Null
foreach ($d in $chosen) {
  foreach ($folder in $menu, $desktop) { Add-Shortcut $folder "$($d.Name)" $Exe "$($d.Address) `"$($d.Name)`"" "$Dir\icon.ico,0" }
  Write-Host "  $($d.Name)"
}
Add-Shortcut $menu 'Uninstall' "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" "-NoProfile -ExecutionPolicy Bypass -File `"$Dir\install.ps1`" -Uninstall" "$env:SystemRoot\System32\shell32.dll,31"
Write-Host 'Done. The shortcuts are on your desktop and in the Start menu.' -ForegroundColor Green
