param([string]$Root, [string]$Shown = "S:")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
if (Test-Path $Root) { Get-ChildItem $Root | Remove-Item -Recurse -Force }
$saves = Join-Path $Root 'saves'; $bk = Join-Path $Root 'backups'
New-Item -ItemType Directory -Force $saves, $bk | Out-Null
$now = Get-Date
function New-Save($id, [int]$files, [int]$kb, [datetime]$mtime) {
  $d = Join-Path $saves $id; New-Item -ItemType Directory -Force $d | Out-Null
  for ($i = 1; $i -le $files; $i++) {
    $f = Join-Path $d ("slot{0}.sav" -f $i)
    $bytes = New-Object byte[] ($kb * 1024); (New-Object Random $i).NextBytes($bytes)
    [IO.File]::WriteAllBytes($f, $bytes); (Get-Item $f).LastWriteTime = $mtime
  }
  $d
}
function New-Backup($id, [datetime]$when, [string]$suffix = '') {
  $d = Join-Path $bk $id; New-Item -ItemType Directory -Force $d | Out-Null
  $zip = Join-Path $d ($when.ToString('yyyy-MM-dd_HHmmss', [Globalization.CultureInfo]::InvariantCulture) + $suffix + '.zip')
  [IO.Compression.ZipFile]::CreateFromDirectory((Join-Path $saves $id), $zip)
}
# current: saves older than newest backup
New-Save 'ember-hollow' 4 300 $now.AddDays(-3) | Out-Null
New-Backup 'ember-hollow' $now.AddDays(-9); New-Backup 'ember-hollow' $now.AddDays(-2)
# changed: saves newer than backup
New-Save 'tidewatch' 6 800 $now.AddHours(-1) | Out-Null
New-Backup 'tidewatch' $now.AddDays(-5)
(Get-ChildItem (Join-Path $saves 'tidewatch'))[0].LastWriteTime = $now.AddMinutes(-20)
# changed recently
New-Save 'iron-meridian' 16 40960 $now.AddDays(-1) | Out-Null
New-Backup 'iron-meridian' $now.AddDays(-30); New-Backup 'iron-meridian' $now.AddDays(-14)
# never backed up
New-Save 'lantern-road' 2 64 $now.AddDays(-6) | Out-Null
# current, backed up just now
New-Save 'quiet-orchard' 3 120 $now.AddMinutes(-30) | Out-Null
New-Backup 'quiet-orchard' $now.AddMinutes(-2)
# no saves yet (folder missing)
$games = @(
  @{ id='ember-hollow';   displayName='Ember Hollow' },
  @{ id='tidewatch';      displayName='Tidewatch' },
  @{ id='iron-meridian';  displayName='Iron Meridian: Siege Edition' },
  @{ id='lantern-road';   displayName='Lantern Road' },
  @{ id='quiet-orchard';  displayName='Quiet Orchard' },
  @{ id='starfall-drift'; displayName='Starfall Drift' }
)
$entries = $games | ForEach-Object { '    { "id": "' + $_.id + '", "displayName": "' + $_.displayName + '", "saveDirTemplate": "' + ($Shown + '/saves/' + $_.id) + '" }' }
$json = "{`n  `"backupRoot`": `"backups`",`n  `"games`": [`n" + ($entries -join ",`n") + "`n  ]`n}`n"
Set-Content -Path (Join-Path $Root 'demo.json') -Value $json -Encoding utf8NoBOM
# empty catalog with backup root
Set-Content -Path (Join-Path $Root 'empty.json') -Value "{`n  `"backupRoot`": `"backups`",`n  `"games`": []`n}`n" -Encoding utf8NoBOM
Write-Output "ok $Root"
