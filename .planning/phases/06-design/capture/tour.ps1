param([string]$Theme = 'dark')
. "$PSScriptRoot/cap.ps1"
function Step($name, [scriptblock]$b) { try { & $b } catch { "FAIL $name : $($_.Exception.Message)" } }
function In-Win($pattern) { $AE::FromHandle([IntPtr](Find-Win $pattern)) }
function Wait-Gone($pattern, $t = 10) { for ($i=0;$i -lt $t*4;$i++){ if (-not ((Wins) -match $pattern)) { return }; Start-Sleep -Milliseconds 250 } }
function ById($root, $id, $t = 15) { $c = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $id); for ($i=0;$i -lt $t*4;$i++){ $e = $root.FindFirst($TS::Descendants, $c); if ($e) { return $e }; Start-Sleep -Milliseconds 250 }; throw "no $id" }
function Dlg($root, $id) { [void](Invoke-El (ById $root $id)); Start-Sleep -Milliseconds 1200 }
function Close-Win($pattern) { $w = In-Win $pattern; [void](Invoke-El (ById $w 'TitleBarCloseButton')); Wait-Gone $pattern }
$pre = $Theme
Start-App "S:/demo.json" | Out-Null
Step reminder { [void](ById $script:Win 'PrimaryButton'); Save-Shot "$pre-01-startup-reminder"; Dlg $script:Win 'CloseButton' }
if ($Theme -eq 'light') { Step theme { Invoke-Named 'Switch theme'; Start-Sleep 1 } }
Step main { Save-Shot "$pre-02-main-list" }
Step picker {
  [void](Invoke-El (RowButton 2 'Restore'))
  $pw = In-Win '^Restore'
  Save-Shot "$pre-03-restore-picker" (Find-Win '^Restore')
  $item = $pw.FindFirst($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)))
  $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep 1
  Save-Shot "$pre-04-restore-picker-selected" (Find-Win '^Restore')
  [void](Invoke-El (Get-Named $item 'Delete archive')); [void](ById $pw 'PrimaryButton'); Start-Sleep 1
  Save-Shot "$pre-05-delete-backup-confirmation" (Find-Win '^Restore')
  Dlg $pw 'CloseButton'
  Close-Win '^Restore'
}
Step ticks {
  $c = New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::CheckBox)
  foreach ($i in 1,2) { (Row $i).FindFirst($TS::Descendants, $c).GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle() }
  Start-Sleep 1; Save-Shot "$pre-06-games-ticked"
  foreach ($i in 1,2) { (Row $i).FindFirst($TS::Descendants, $c).GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle() }
}
Step search {
  $e = $script:Win.FindFirst($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)))
  Set-Text $e 'tide'; Save-Shot "$pre-07-search-match"
  Set-Text $e 'zelda'; Save-Shot "$pre-08-search-no-match"
  Set-Text $e ''
}
Step addgame {
  Invoke-Named 'Add game'; $w = In-Win 'Add'; Save-Shot "$pre-09-add-game" (Find-Win 'Add')
  $e = $w.FindFirst($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)))
  Set-Text $e 'Hol'; Start-Sleep 1; # the suggestion popup closes when the window is not focused, so it is not captured
  Dump $w 'Button|Edit|Text' | Select-Object -First 30
  Close-Win 'Add'
}
Step about { Invoke-Named 'About'; Save-Shot "$pre-11-about" (Find-Win 'About'); $w = In-Win 'About'; Dump $w 'Button|Hyperlink'; 
  $x = $w.FindFirst($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, 'TitleBarCloseButton'))); [void](Invoke-El $x); Wait-Gone 'About' }
if ($Theme -eq 'dark') {
Step error { [void](Invoke-El (RowButton 5 'Back up')); Start-Sleep 2; Save-Shot "$pre-12-backup-no-saves"; Dlg $script:Win 'CloseButton' }
Step busyrow {
  [void](Invoke-El (RowButton 2 'Back up')); Start-Sleep -Milliseconds 1500; Save-Shot "$pre-13-row-busy"
  Start-Sleep -Milliseconds 1500; Save-Shot "$pre-14-row-busy-later"
  for ($i=0;$i -lt 60;$i++){ Start-Sleep 1; if ((Row 2).FindFirst($TS::Descendants,(New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty,'Back up')))) { break } }
  Start-Sleep -Milliseconds 300; Save-Shot "$pre-15-backup-success-message"
}
Step bulk {
  Get-ChildItem S:/saves/iron-meridian/*.sav | ForEach-Object { $_.LastWriteTime = Get-Date }
  Invoke-Named 'Refresh'; Start-Sleep 4; Save-Shot "$pre-16-after-refresh"
  Invoke-Named 'Back up all changed'; Start-Sleep 2; # no confirmation in v1; the next shot shows the progress panel
  $ok = Get-Named $script:Win 'Back up now'; if ($ok) { [void](Invoke-El $ok); Start-Sleep 2 }
  Save-Shot "$pre-18-bulk-progress"
  $x = $script:Win.FindFirst($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, 'TitleBarCloseButton'))); [void](Invoke-El $x); Start-Sleep 1
  Save-Shot "$pre-19-close-while-running"
  for ($i=0;$i -lt 90;$i++){ Start-Sleep 1; if (-not (Get-Named $script:Win 'Cancel') -and (Get-Named $script:Win 'Back up all changed').Current.IsEnabled) { break } }
  Start-Sleep 1; Save-Shot "$pre-20-bulk-done"
  $okb = Get-Named $script:Win 'OK'; if ($okb) { [void](Invoke-El $okb) }
}
Step restore {
  [void](Invoke-El (RowButton 2 'Restore')); $pw = In-Win '^Restore'
  $item = $pw.FindFirst($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)))
  $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep 1
  Invoke-Named 'Restore' $pw
  $pb = ById $script:Win 'PrimaryButton' 120; Start-Sleep 1
  Save-Shot "$pre-21-restore-confirmation"
  try { $pb.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } catch {}; Start-Sleep -Milliseconds 800; Save-Shot "$pre-22-restore-progress"
  for ($i=0;$i -lt 60;$i++){ Start-Sleep 1; if ((Row 2).FindFirst($TS::Descendants,(New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty,'Back up')))) { break } }
  Start-Sleep -Milliseconds 300; Save-Shot "$pre-23-restore-done"
}
}
Step empty { Start-App "S:/empty.json" | Out-Null; if ($Theme -eq 'light') { Invoke-Named 'Switch theme' }; Save-Shot "$pre-24-empty-state" }
Step scan { Invoke-Named 'Scan'; Start-Sleep 6; Wins; $h = Find-Win 'Find|Scan'; Save-Shot "$pre-25-find-games" $h }
Get-Process SavegameBunker -ErrorAction SilentlyContinue | Stop-Process -Force
