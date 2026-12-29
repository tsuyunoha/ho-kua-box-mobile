# Turns "start server hidden at Windows sign-in" on or off. ASCII only.
$link = Join-Path ([Environment]::GetFolderPath('Startup')) 'ho-kua-box-mobile.lnk'
$server = Join-Path $PSScriptRoot 'server.ps1'

# stop a server that is already running (hidden or from start.bat)
Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" |
    Where-Object { $_.CommandLine -like '*ho-kua-box-mobile*server.ps1*' } |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Force }

if (Test-Path -LiteralPath $link) {
    Remove-Item -LiteralPath $link
    Write-Host 'Autostart OFF. Server stopped.'
    exit
}

$shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
$shortcut.TargetPath = 'powershell.exe'
$shortcut.Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$server`""
$shortcut.WorkingDirectory = $PSScriptRoot
$shortcut.WindowStyle = 7
$shortcut.Save()
Start-Process -FilePath $link
Start-Sleep -Seconds 3

$running = Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" |
    Where-Object { $_.CommandLine -like '*ho-kua-box-mobile*server.ps1*' }
if (-not $running) { Write-Host 'Server did not start. Run start.bat to see the error.'; exit 1 }
$key = (Get-Content (Join-Path $PSScriptRoot 'key.txt') -TotalCount 1).Trim()
Write-Host 'Autostart ON. Server is running in the background.'
Write-Host "Open on your phone: http://$([System.Net.Dns]::GetHostName()).local:8765/$key/"
