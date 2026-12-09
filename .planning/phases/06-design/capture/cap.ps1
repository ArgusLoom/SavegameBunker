# Helpers: dot-source. Start-App, Save-Shot, Get-Buttons, Invoke-Named
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class W {
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint f);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int s);
  public struct RECT { public int L, T, R, B; }
}
"@
$script:Exe = (Resolve-Path "$PSScriptRoot/../../../../src/SavegameBunker/bin/Release/net10.0-windows/SavegameBunker.exe").Path
$script:Out = (Resolve-Path "$PSScriptRoot/../screenshots").Path
New-Item -ItemType Directory -Force $script:Out | Out-Null
$AE = [System.Windows.Automation.AutomationElement]
$TS = [System.Windows.Automation.TreeScope]
function Start-App($catalog) {
  Get-Process SavegameBunker -ErrorAction SilentlyContinue | Stop-Process -Force
  $p = Start-Process $script:Exe -ArgumentList "`"$catalog`"" -PassThru
  for ($i=0; $i -lt 60; $i++) { Start-Sleep -Milliseconds 500; $p.Refresh(); if ($p.MainWindowHandle -ne 0) { break } }
  Start-Sleep -Seconds 3
  $script:P = $p; $script:Win = $AE::FromHandle($p.MainWindowHandle); $p
}
function Get-TopWindows {
  $cond = New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $script:P.Id)
  $AE::RootElement.FindAll($TS::Children, $cond)
}
function Save-Shot($name, $hwnd = 0) {
  if ($hwnd -eq 0) { $script:P.Refresh(); $hwnd = $script:P.MainWindowHandle }
  $r = New-Object W+RECT; [void][W]::DwmGetWindowAttribute([IntPtr]$hwnd, 9, [ref]$r, 16)
  $w = $r.R - $r.L; $h = $r.B - $r.T
  $o = New-Object W+RECT; [void][W]::GetWindowRect([IntPtr]$hwnd, [ref]$o)
  $bmp = New-Object System.Drawing.Bitmap ($o.R - $o.L), ($o.B - $o.T)
  $g = [System.Drawing.Graphics]::FromImage($bmp); $hdc = $g.GetHdc()
  [void][W]::PrintWindow([IntPtr]$hwnd, $hdc, 2); $g.ReleaseHdc($hdc); $g.Dispose()
  $crop = $bmp.Clone((New-Object System.Drawing.Rectangle ($r.L - $o.L), ($r.T - $o.T), $w, $h), $bmp.PixelFormat)
  $crop.Save((Join-Path $script:Out "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose(); $crop.Dispose()
  "shot $name ${w}x$h"
}
function Get-Named($root, $name) {
  $cond = New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $name)
  $root.FindFirst($TS::Descendants, $cond)
}
function Invoke-El($el) {
  $pat = $null
  if ($el.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$pat)) { $pat.Invoke(); return $true }
  if ($el.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern, [ref]$pat)) { $pat.Toggle(); return $true }
  if ($el.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern, [ref]$pat)) { $pat.Expand(); return $true }
  $false
}
function Invoke-Named($name, $root = $null) {
  if (-not $root) { $root = $script:Win }
  $el = Get-Named $root $name; if (-not $el) { throw "not found: $name" }
  [void](Invoke-El $el); Start-Sleep -Milliseconds 1500
}
function Dump($root = $null, $types = 'Button|MenuItem|CheckBox|Hyperlink|Edit|Text|DataItem|Window') {
  if (-not $root) { $root = $script:Win }
  $root.FindAll($TS::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object {
    $t = $_.Current.ControlType.ProgrammaticName -replace 'ControlType\.',''
    if ($t -match $types) { "{0,-10} {1} [{2}]" -f $t, $_.Current.Name, $_.Current.AutomationId }
  }
}
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class K {
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte sc, uint f, UIntPtr e);
  public static void Press(byte vk){ keybd_event(vk,0,0,UIntPtr.Zero); keybd_event(vk,0,2,UIntPtr.Zero); }
}
"@
function Save-Screen($name, $hwnd = 0) {
  if ($hwnd -eq 0) { $script:P.Refresh(); $hwnd = $script:P.MainWindowHandle }
  [void][W]::SetForegroundWindow([IntPtr]$hwnd); Start-Sleep -Milliseconds 400
  $r = New-Object W+RECT; [void][W]::DwmGetWindowAttribute([IntPtr]$hwnd, 9, [ref]$r, 16)
  $bmp = New-Object System.Drawing.Bitmap ($r.R-$r.L), ($r.B-$r.T)
  $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size); $g.Dispose()
  $bmp.Save((Join-Path $script:Out "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose(); "screen $name"
}
function Rows { $c = New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::DataItem); @($script:Win.FindAll($TS::Descendants, $c)) }
function Row($i) { (Rows)[$i] }
function RowButton($i, $name) { Get-Named (Row $i) $name }
function Set-Text($el, $text) { $el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($text); Start-Sleep -Milliseconds 800 }
function Tops { Get-TopWindows | ForEach-Object { "TOP: {0} hwnd={1}" -f $_.Current.Name, $_.Current.NativeWindowHandle } }
Add-Type @"
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class E {
  delegate bool CB(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(CB cb, IntPtr l);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  public static List<string> List(uint pid){ var r=new List<string>(); EnumWindows((h,l)=>{ uint p; GetWindowThreadProcessId(h,out p); if(p==pid && IsWindowVisible(h)){ var s=new StringBuilder(256); GetWindowText(h,s,256); r.Add(h.ToInt64()+"|"+s);} return true;}, IntPtr.Zero); return r; }
}
"@
function Find-Win($pattern, $timeout = 15) {
  for ($i=0; $i -lt $timeout*4; $i++) {
    foreach ($w in [E]::List([uint32]$script:P.Id)) { $h,$t = $w -split '\|',2; if ($t -match $pattern) { Start-Sleep -Milliseconds 800; return [int64]$h } }
    Start-Sleep -Milliseconds 250 }
  throw "window not found: $pattern"
}
function Wins { [E]::List([uint32]$script:P.Id) }
function Attach { $script:P = Get-Process SavegameBunker | Select-Object -First 1; $script:Win = $AE::FromHandle($script:P.MainWindowHandle) }
