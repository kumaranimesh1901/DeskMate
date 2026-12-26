# For the tests on GitHub's Windows 11: its welcome screen covers the whole desktop, and DeskMate hides from anything that does.
reg add HKLM\SOFTWARE\Policies\Microsoft\Windows\OOBE /v DisablePrivacyExperience /t REG_DWORD /d 1 /f
Get-Process | Where-Object Name -Match 'WWAHost|CloudExperience|OOBE' | ForEach-Object { $_.Name; Stop-Process $_ -Force -ErrorAction SilentlyContinue }
# Then the Start menu opens by itself. It comes back closed.
Start-Sleep 8; Stop-Process -Name StartMenuExperienceHost, SearchHost -Force -ErrorAction SilentlyContinue
Start-Sleep 5; (Get-Process | Where-Object SessionId -EQ (Get-Process -Id $PID).SessionId | ForEach-Object Name | Sort-Object -Unique) -join ' '
