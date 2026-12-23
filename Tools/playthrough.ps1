# A bot plays the first hour and reports what is wrong with it. Only when you run it, never by itself.
#   powershell -ExecutionPolicy Bypass -File Tools\playthrough.ps1                 (or double-click Tools\playthrough.bat)
#   ... -Quick              the same route with the hunting cut short (about 25 minutes instead of over an hour)
#   ... -Story              goes where the story leads and asks everyone everything (about 90 minutes)
#   ... -Class warrior      inventor (default), warrior, or both (one after the other)
#   ... -Builds Test        play Builds\ServerTest and Builds\ClientTest instead of the launcher's builds
# A real client makes a new character on its own test server (port 7881, or the next free one up to 7889;
# a throwaway save; your own save and server are left alone) and plays: Ruth and her tutorial, the Ford, hunting to level 4, the bridge, the Reborn
# town, and the dungeon down to Ezra (Assets/WaterRoad/Scripts/Runtime/Dev/Playthrough.cs).
# Every run also writes story.md: all the player was told, in order, with pictures. Does the story come across? Give
# that folder to someone who knows nothing about the game, with Tools\story-reader.md.
# The report opens at the end: Builds\Playthroughs\<time>-<class>\report.html, with run.json, both logs and
# screenshots beside it. Balance is measured against the design targets and against the last run of the same kind.
# -FromRun FOLDER writes the report again from a run already made.
param([ValidateSet('inventor', 'warrior', 'both')][string]$Class = 'inventor', [switch]$Quick, [switch]$Story, [int]$Minutes = 0, [int]$Port = 7881,
  [string]$Builds = '', [string]$ServerDir = '', [string]$ClientDir = '', [string]$Out = '', [string]$FromRun = '',
  [int]$Width = 960, [int]$Height = 540, [switch]$NoOpen)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (-not $Out) { $Out = Join-Path (Join-Path $root 'Builds') 'Playthroughs' }
if (-not $ServerDir) { $ServerDir = Join-Path $root "Builds\Server$Builds" }
if (-not $ClientDir) { $ClientDir = Join-Path $root "Builds\Client$Builds" }
$mode = 'full'; if ($Quick) { $mode = 'quick' }; if ($Story) { $mode = 'story' }
if ($Minutes -le 0) { $Minutes = 100; if ($mode -eq 'quick') { $Minutes = 45 } }

# Design targets (docs/BALANCE.md): an even solo fight lasts 15 to 21 s.
$FightMin = 15; $FightMax = 21
$MemoryLimitGB = 8      # a client or server whose private memory passes this is stopped: a runaway one takes the whole PC down with it
$DriftShare = 0.25      # a number this far from the last run's is called drift

function Enc($s) { [System.Net.WebUtility]::HtmlEncode([string]$s) }
function Mmss([double]$s) { $t = [int][math]::Floor($s); '{0}:{1:00}' -f [math]::Floor($t / 60), ($t % 60) }
function Avg($xs) { $a = @($xs); if ($a.Count -eq 0) { return 0 } ; [math]::Round(($a | Measure-Object -Average).Average, 2) }

# Exceptions in a Unity log, one per kind with a count. The first "at" line says where.
function Get-LogExceptions([string]$path) {
  $found = @{}
  if (-not (Test-Path $path)) { return @() }
  $lines = @(Get-Content $path)
  for ($i = 0; $i -lt $lines.Count; $i++) {
    if ($lines[$i] -notmatch '^\s*([A-Za-z_][\w\.]*(Exception|Error)): ' -and $lines[$i] -notmatch '^(Assertion failed|Crash!!!)') { continue }
    $where = ''
    for ($k = $i + 1; $k -lt [math]::Min($i + 25, $lines.Count); $k++) { if ($lines[$k] -match 'WaterRoad\.') { $where = $lines[$k].Trim(); break } }
    $key = $lines[$i].Trim() + ' (' + $where + ')'
    if ($found.ContainsKey($key)) { $found[$key]++ } else { $found[$key] = 1 }
  }
  @($found.GetEnumerator() | ForEach-Object { [pscustomobject]@{ title = $_.Key; count = $_.Value } })
}

# Anyone but the bot who came into its world (another test's client on the same port): the run proves nothing then.
function Get-Strangers([string]$dir, [string]$cls) {
  $own = 'Pilot'; if ($cls -eq 'warrior') { $own = 'Strider' }
  $log = Join-Path $dir 'server.log'
  if (-not (Test-Path $log)) { return @() }
  @(Get-Content $log | ForEach-Object { if ($_ -match '^\[WaterRoad\] (.+?) enters .+ \(bound: ') { $Matches[1] } } | Where-Object { $_ -ne $own } | Sort-Object -Unique)
}

# Everything the report says, worked out from a run's folder.
function Get-Summary([string]$dir) {
  $run = Get-Content (Join-Path $dir 'run.json') -Raw | ConvertFrom-Json
  $end = $null
  if (Test-Path (Join-Path $dir 'end.json')) { $end = Get-Content (Join-Path $dir 'end.json') -Raw | ConvertFrom-Json }
  $fair = @($run.fights | Where-Object { -not $_.assisted -and $_.result -eq 'won' })
  $even = @($fair | Where-Object { $_.enemyLevel -eq $_.level -and $_.attackers -le 1 })
  $byEnemy = @($run.fights | Where-Object { -not $_.assisted } | Group-Object enemy | ForEach-Object {
      $g = @($_.Group); $won = @($g | Where-Object { $_.result -eq 'won' })
      [pscustomobject]@{ enemy = $_.Name; fights = $g.Count; lost = @($g | Where-Object { $_.result -eq 'died' }).Count
        levels = (@($g | ForEach-Object { $_.enemyLevel } | Sort-Object -Unique) -join ', ')
        seconds = Avg ($won | ForEach-Object { $_.seconds }); hpLost = Avg ($won | ForEach-Object { [math]::Max(0.0, [double]$_.hpStart - $_.hpEnd) })
        crowd = (@($g | ForEach-Object { $_.attackers }) | Measure-Object -Maximum).Maximum }
    } | Sort-Object fights -Descending)
  $numbers = [ordered]@{
    'Even fight, seconds' = Avg ($even | ForEach-Object { $_.seconds })
    'Health lost in an even fight, %' = 100 * (Avg ($even | ForEach-Object { [math]::Max(0.0, [double]$_.hpStart - $_.hpEnd) }))
    'Deaths' = @($run.deaths | Where-Object { -not $_.assisted }).Count
    'XP a minute, hunting at the Ford' = 0
    'Minutes in the first quest' = [math]::Round((@($run.legs | Where-Object { $_.id -like 'quest_*' } | ForEach-Object { $_.seconds }) | Measure-Object -Sum).Sum / 60, 1)
    'Share of time resting, %' = 0
  }
  $h = $run.legs | Where-Object { $_.id -eq 'hunt_ford' } | Select-Object -First 1
  if ($h -and $h.seconds -gt 60) { $numbers['XP a minute, hunting at the Ford'] = [math]::Round($h.xp / ($h.seconds / 60), 1) }
  if ($run.seconds -gt 0) { $numbers['Share of time resting, %'] = [math]::Round(100 * $run.resting / $run.seconds, 1) }
  foreach ($r in @($run.levels | Where-Object { $_.level -gt 1 -and $_.level -le 4 })) { if (-not $numbers.Contains("Minutes to level $($r.level)")) { $numbers["Minutes to level $($r.level)"] = [math]::Round($r.at / 60, 1) } }

  $crashes = @()
  if ($end) {
    if ($end.serverDied) { $crashes += "The server crashed or stopped during the run (exit code $($end.serverExit))." }
    if ($end.memoryWho) { $crashes += "The $($end.memoryWho) used too much memory and was stopped: $($end.memoryGB) GB (the limit is $($end.memoryLimitGB) GB), at $(Mmss $end.memoryAt), during: $($end.memoryLeg)." }
    elseif ($end.froze) { $crashes += "The game stopped answering for two minutes and was closed (last heard from at $(Mmss $run.seconds))." }
    elseif (-not $end.clientDone) { $crashes += "The game closed before the bot was done (exit code $($end.clientExit), at $(Mmss $run.seconds))." }
  }
  [pscustomobject]@{ run = $run; numbers = $numbers; evenCount = $even.Count; byEnemy = $byEnemy; crashes = $crashes
    serverErrors = @(Get-LogExceptions (Join-Path $dir 'server.log')) }
}

# The last finished, undisturbed run of the same class and mode, for drift.
function Get-LastRun([string]$dir, $run) {
  $me = (Get-Item $dir).FullName
  Get-ChildItem (Split-Path $me -Parent) -Directory | Where-Object { $_.FullName -ne $me -and $_.Name -lt (Split-Path $me -Leaf) -and (Test-Path (Join-Path $_.FullName 'run.json')) } |
    Sort-Object Name -Descending | ForEach-Object {
      $r = $null; try { $r = Get-Content (Join-Path $_.FullName 'run.json') -Raw | ConvertFrom-Json } catch { }
      if ($r -and $r.cls -eq $run.cls -and $r.mode -eq $run.mode -and $r.finished -and @(Get-Strangers $_.FullName $r.cls).Count -eq 0) { $_.FullName }
    } | Select-Object -First 1
}

function Write-Report([string]$dir) {
  $s = Get-Summary $dir; $run = $s.run
  $strangers = @(Get-Strangers $dir $run.cls); $disturbed = ''
  if ($strangers.Count) { $disturbed = "This run was disturbed: $($strangers -join ', ') joined the bot's server. Don't rely on its findings; later runs aren't compared with it." }
  $lastDir = Get-LastRun $dir $run
  $last = $null; if ($lastDir) { $last = (Get-Summary $lastDir).numbers }

  # Balance: against the targets, then against the last run.
  $drift = @()
  $sec = $s.numbers['Even fight, seconds']
  if ($s.evenCount -ge 3 -and ($sec -lt $FightMin -or $sec -gt $FightMax)) {
    $word = 'short'; if ($sec -gt $FightMax) { $word = 'long' }
    $drift += "Even fights are too ${word}: $sec s on average over $($s.evenCount) (target $FightMin to $FightMax s)."
  }
  foreach ($i in @($run.issues | Where-Object { $_.kind -eq 'wall' -or $_.kind -eq 'pace' })) { $drift += "$($i.title). $($i.detail)" }
  $rows = foreach ($k in $s.numbers.Keys) {
    $now = [double]$s.numbers[$k]; $was = $null; $note = ''
    if ($last -and $last.Contains($k)) {
      $was = [double]$last[$k]
      if ($was -gt 0 -and [math]::Abs($now - $was) / $was -gt $DriftShare -and [math]::Abs($now - $was) -ge 1.5) {
        $note = 'moved'
        $drift += "${k}: $now, was $was in the last run."
      }
    }
    [pscustomobject]@{ name = $k; now = $now; was = $was; note = $note }
  }

  $exceptions = @($run.issues | Where-Object { $_.kind -eq 'exception' })
  $soft = @($run.issues | Where-Object { $_.kind -eq 'softlock' })
  $stuck = @($run.issues | Where-Object { $_.kind -eq 'stuck' })
  $snags = @($run.issues | Where-Object { $_.kind -eq 'snag' })
  $bot = @($run.issues | Where-Object { $_.kind -eq 'bot' })
  $crashCount = $s.crashes.Count + $exceptions.Count + $s.serverErrors.Count

  $ending = 'The bot played the whole route.'
  if (-not $run.finished) {
    $at = 'starting up'; if (@($run.legs).Count) { $at = @($run.legs)[-1].title }
    $ending = "The run ended early, during: $at."
    if ($run.timeUp) { $ending = "The run used up its minutes during: $at. Later parts were not played." }
  }

  $h = New-Object System.Text.StringBuilder
  function Add([string]$t) { [void]$h.AppendLine($t) }
  function IssueList($list, [string]$none) {
    if (@($list).Count -eq 0) { Add "<p class=ok>$none</p>"; return }
    foreach ($i in $list) {
      $times = ''; if ($i.count -gt 1) { $times = " <b>&times;$($i.count)</b>" }
      Add "<div class=issue><h3>$(Enc $i.title)$times</h3><p>$(Enc $i.detail)</p><p class=dim>At $(Mmss $i.at), during: $(Enc $i.leg). Go there: <code>/tp $([math]::Round($i.x)) $([math]::Round($i.z))</code></p>"
      if ($i.shot -and (Test-Path (Join-Path $dir $i.shot))) { Add "<a href='$($i.shot)'><img src='$($i.shot)' alt='Screenshot at this moment'></a>" }
      Add '</div>'
    }
  }
  Add "<!doctype html><html lang=en><head><meta charset=utf-8><meta name=viewport content='width=device-width'><title>Playthrough $(Enc $run.started)</title><style>
body{font:16px/1.5 Segoe UI,system-ui,sans-serif;background:#14191a;color:#e6e2d8;max-width:980px;margin:32px auto;padding:0 20px}
h1{font-size:28px;margin:0}h2{font-size:21px;margin:36px 0 10px;border-bottom:1px solid #38403f;padding-bottom:6px}h3{font-size:16px;margin:0}
.dim{color:#a3a89f}.ok{color:#8fc79a}.bad{color:#f0907a}.tiles{display:grid;grid-template-columns:repeat(auto-fit,minmax(150px,1fr));gap:10px;margin:22px 0}
.tile{background:#1e2526;border-radius:8px;padding:12px 14px}.tile b{display:block;font-size:28px;line-height:1.2}
.issue{background:#1e2526;border-radius:8px;padding:12px 14px;margin:10px 0}.issue p{margin:4px 0;overflow-wrap:anywhere}img{max-width:100%;border-radius:6px;margin-top:8px}
.scroll{overflow-x:auto}table{border-collapse:collapse;width:100%}th,td{text-align:left;padding:6px 10px;border-bottom:1px solid #2b3332;vertical-align:top}th{color:#a3a89f;font-weight:600}td.n,th.n{text-align:right;font-variant-numeric:tabular-nums}code{background:#2b3332;padding:1px 6px;border-radius:4px}</style></head><body>"
  Add "<h1>Bot playthrough: $(Enc $run.cls)</h1><p class=dim>$(Enc $run.started), $($run.mode) run, $(Mmss $run.seconds) played, reached level $($run.level). $(Enc $ending)</p><div class=tiles>"
  foreach ($t in @(@('Crashes and errors', $crashCount), @('Softlocks', $soft.Count), @('Stuck points', $stuck.Count), @('Balance notes', $drift.Count), @('Deaths', @($run.deaths).Count), @('Times it needed a cheat', $run.cheats))) {
    $c = ''; if ($t[1] -gt 0 -and $t[0] -notlike 'Deaths') { $c = ' class=bad' }
    Add "<div class=tile><b$c>$($t[1])</b>$($t[0])</div>"
  }
  Add '</div>'
  if ($disturbed) { Add "<div class=issue><h3 class=bad>$(Enc $disturbed)</h3></div>" }
  Add '<h2>Crashes and errors</h2>'
  foreach ($c in $s.crashes) { Add "<div class=issue><h3 class=bad>$(Enc $c)</h3></div>" }
  if ($crashCount -eq 0) { Add '<p class=ok>None.</p>' }
  if ($exceptions.Count) { IssueList $exceptions '' }
  foreach ($e in $s.serverErrors) { Add "<div class=issue><h3>Server: $(Enc $e.title) <b>&times;$($e.count)</b></h3></div>" }
  Add '<h2>Softlocks</h2>'; IssueList $soft 'None: every step moved on by itself.'
  Add '<h2>Stuck points</h2>'; IssueList $stuck 'None: the bot walked everywhere it needed to.'
  Add '<h2>Balance</h2>'
  if ($drift.Count) { Add '<ul>'; foreach ($d in $drift) { Add "<li>$(Enc $d)</li>" }; Add '</ul>' } else { Add '<p class=ok>Nothing out of line.</p>' }
  $lastName = 'no earlier run'; if ($lastDir) { $lastName = Split-Path $lastDir -Leaf }
  Add "<div class=scroll><table><tr><th>Number</th><th class=n>This run</th><th class=n>Last run ($(Enc $lastName))</th></tr>"
  foreach ($r in $rows) { $c = ''; if ($r.note) { $c = ' bad' }; $w = '-'; if ($null -ne $r.was) { $w = $r.was }; Add "<tr><td>$($r.name)</td><td class='n$c'>$($r.now)</td><td class=n>$w</td></tr>" }
  Add '</table></div><p class=dim>Even fights: same level, one enemy, no cheats. The bot plays steadily but not cleverly, so read its deaths as a careless player''s.</p>'
  Add '<h2>The route</h2><div class=scroll><table><tr><th>Part</th><th>Result</th><th class=n>Time</th><th class=n>Level</th><th class=n>Kills</th><th class=n>Deaths</th></tr>'
  foreach ($l in $run.legs) {
    $res = $l.result; if ($res -eq 'running') { $res = 'not finished' }
    $c = 'ok'; if ($res -ne 'ok') { $c = 'bad' }
    $note = ''; if ($l.note) { $note = "<br><span class=dim>$(Enc $l.note)</span>" }
    $lv = "$($l.levelIn)"; if ($l.levelOut -gt $l.levelIn) { $lv = "$($l.levelIn) to $($l.levelOut)" }
    Add "<tr><td>$(Enc $l.title)$note</td><td class=$c>$res</td><td class=n>$(Mmss $l.seconds)</td><td class=n>$lv</td><td class=n>$($l.kills)</td><td class=n>$($l.deaths)</td></tr>"
  }
  Add '</table></div><h2>Fights by enemy</h2><div class=scroll><table><tr><th>Enemy</th><th>Levels</th><th class=n>Fights</th><th class=n>Lost</th><th class=n>Seconds to win</th><th class=n>Health lost</th><th class=n>Most at once</th></tr>'
  foreach ($e in $s.byEnemy) { Add "<tr><td>$(Enc $e.enemy)</td><td>$($e.levels)</td><td class=n>$($e.fights)</td><td class=n>$($e.lost)</td><td class=n>$($e.seconds)</td><td class=n>$([math]::Round(100 * $e.hpLost))%</td><td class=n>$($e.crowd)</td></tr>" }
  Add '</table></div>'
  if (@($run.deaths).Count) {
    Add '<h2>Deaths</h2><div class=scroll><table><tr><th>When</th><th>To</th><th class=n>Level</th><th>During</th><th>Where</th></tr>'
    foreach ($d in $run.deaths) { Add "<tr><td>$(Mmss $d.at)</td><td>$(Enc $d.cause)</td><td class=n>$($d.level)</td><td>$(Enc $d.leg)</td><td><code>/tp $([math]::Round($d.x)) $([math]::Round($d.z))</code></td></tr>" }
    Add '</table></div>'
  }
  if ($snags.Count) { Add '<h2>Small snags</h2>'; IssueList $snags '' }
  if ($bot.Count) { Add '<h2>The bot''s own limits</h2>'; IssueList $bot '' }
  Add '</body></html>'
  $file = Join-Path $dir 'report.html'
  [IO.File]::WriteAllText($file, $h.ToString(), (New-Object Text.UTF8Encoding($false)))

  Write-Host "== playthrough: $($run.cls), $($run.mode) =="
  if ($disturbed) { Write-Host "  DISTURBED $disturbed" }
  Write-Host "$ending Level $($run.level) after $(Mmss $run.seconds)."
  Write-Host "Crashes and errors $crashCount, softlocks $($soft.Count), stuck points $($stuck.Count), balance notes $($drift.Count), deaths $(@($run.deaths).Count), cheats needed $($run.cheats)"
  foreach ($x in $s.crashes) { Write-Host "  CRASH $x" }
  foreach ($x in $s.serverErrors) { Write-Host "  SERVER ERROR x$($x.count) $($x.title)" }
  foreach ($x in @($run.issues | Where-Object { $_.kind -ne 'snag' })) { Write-Host "  $($x.kind.ToUpper()) x$($x.count) $($x.title) at ($([math]::Round($x.x)), $([math]::Round($x.z)))" }
  foreach ($x in $drift) { Write-Host "  BALANCE $x" }
  Write-Host "Report: $file"
  if (Test-Path (Join-Path $dir 'story.md')) { Write-Host "What the player was told: $(Join-Path $dir 'story.md')" }
  $file
}

# Who holds a UDP port here (process ids), so the bot can never end up on somebody else's server.
function Get-PortOwners([int]$p) { @(Get-NetUDPEndpoint -LocalPort $p -ErrorAction SilentlyContinue | ForEach-Object { $_.OwningProcess } | Sort-Object -Unique) }

# The bot swaps run.json for a newer one every 5 s, so for an instant it can be missing or in use: look again.
# If the game died in the middle of a swap, the newer one is still beside it as run.json.tmp.
function Read-Run([string]$path) {
  for ($try = 0; $try -lt 20; $try++) {
    try { $got = Get-Content $path -Raw -ErrorAction Stop | ConvertFrom-Json; if ($got) { return $got } } catch { }
    Start-Sleep -Milliseconds 150
  }
  if (-not (Test-Path $path) -and (Test-Path "$path.tmp")) { Copy-Item "$path.tmp" $path }
  Get-Content $path -Raw | ConvertFrom-Json
}

function Invoke-Run([string]$cls) {
  foreach ($p in @((Join-Path $ServerDir 'WaterRoadServer.exe'), (Join-Path $ClientDir 'WaterRoad.exe'))) { if (-not (Test-Path $p)) { throw "No build at $p" } }
  $name = (Get-Date -Format 'yyyy-MM-dd_HHmm') + "-$cls"; if ($mode -ne 'full') { $name += "-$mode" }
  $dir = Join-Path $Out $name
  New-Item -ItemType Directory -Force $dir | Out-Null
  $json = Join-Path $dir 'run.json'
  foreach ($old in @('run.json', 'end.json')) { Remove-Item (Join-Path $dir $old) -ErrorAction SilentlyContinue }
  $db = Join-Path $dir 'save.db'
  Remove-Item "$db*" -ErrorAction SilentlyContinue
  $server = $null; $client = $null
  $use = $Port
  $lastPort = [math]::Max($Port, 7889)
  while (@(Get-PortOwners $use).Count) { $use++; if ($use -gt $lastPort) { throw "Every port from $Port to $lastPort is taken by another server. Close one, or pass -Port." } }
  if ($use -ne $Port) { Write-Host "Port $Port is taken by another server; using $use." }
  $done = $false; $froze = $false; $serverDied = $false; $over = $null; $peak = @{ client = 0.0; server = 0.0 }
  try {
    $server = Start-Process (Join-Path $ServerDir 'WaterRoadServer.exe') -PassThru -WindowStyle Hidden `
      -ArgumentList @('-batchmode', '-nographics', '-dev', '-port', "$use", "`"-db=$db`"", '-logFile', "`"$dir\server.log`"")
    $null = $server.Handle   # keeps the exit code readable after it ends
    # Its own server must be the one listening before the bot connects.
    $by = (Get-Date).AddSeconds(60)
    while (@(Get-PortOwners $use) -notcontains $server.Id) {
      if ($server.HasExited) { throw "The test server stopped before it was listening: see $dir\server.log" }
      if ((Get-Date) -gt $by) { throw "The test server never listened on port ${use}: see $dir\server.log" }
      Start-Sleep 1
    }
    Start-Sleep 2
    $era = 'modern'; $who = 'Pilot'; if ($cls -eq 'warrior') { $era = 'stone_age'; $who = 'Strider' }
    $client = Start-Process (Join-Path $ClientDir 'WaterRoad.exe') -PassThru -ArgumentList @('-screen-fullscreen', '0', '-screen-width', "$Width", '-screen-height', "$Height",
      '-connect', '127.0.0.1', '-port', "$use", '-login', 'pilot:river2212', '-character', "${who}:$era", '-playthrough', $mode, '-class', $cls, '-minutes', "$Minutes",
      '-report', "`"$dir`"", '-quitafter', "$(($Minutes + 12) * 60)", '-logFile', "`"$dir\client.log`"")
    $null = $client.Handle
    Write-Host "A bot is playing the first hour as a new $cls (up to $Minutes minutes). Leave its window open; you can use the PC meanwhile."
    $begun = Get-Date; $said = ''; $wrote = $null
    while (-not $client.HasExited) {
      Start-Sleep 2
      foreach ($p in @(@('client', $client), @('server', $server))) {
        if ($p[1].HasExited) { continue }
        $p[1].Refresh(); $gb = [math]::Round($p[1].PrivateMemorySize64 / 1GB, 2)
        if ($gb -gt $peak[$p[0]]) { $peak[$p[0]] = $gb }
        if ($gb -gt $MemoryLimitGB -and -not $over) { $over = @{ who = $p[0]; gb = $gb } }
      }
      if ($over) { Write-Host "The $($over.who) uses $($over.gb) GB of memory, more than $MemoryLimitGB GB: stopping the run."; break }
      if ($server.HasExited -and -not $serverDied) { $serverDied = $true; Write-Host 'The server has stopped.'; Start-Sleep 10 }
      $file = Get-Item $json -ErrorAction SilentlyContinue
      if ($file) { $wrote = $file.LastWriteTime }
      if (-not $wrote) {
        if (((Get-Date) - $begun).TotalSeconds -gt 180) { throw "The game never started the playthrough. This build is probably older than the playthrough tool: rebuild, or pass -Builds Test." }
        continue
      }
      # The bot saves every 5 s while it plays (and not while logging in and loading, so be patient at the start).
      $quiet = ((Get-Date) - $wrote).TotalSeconds
      if ($quiet -gt 150 -or ($serverDied -and $quiet -gt 30)) { $froze = -not $serverDied; break }
      try { $r = Read-Run $json } catch { continue }
      if (@($r.legs).Count) { $now = @($r.legs)[-1].title; if ($now -ne $said) { $said = $now; Write-Host ("{0,6}  level {1}  {2}" -f (Mmss $r.seconds), $r.level, $now) } }
    }
    if ($over) {
      # Stopped before anything else, reading the run included.
      foreach ($p in @($client, $server)) { if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue; [void]$p.WaitForExit(10000) } }
      $over.at = [math]::Round(((Get-Date) - $begun).TotalSeconds); $over.leg = 'starting up, before the bot began'
      if (-not $wrote) { [IO.File]::WriteAllText($json, (@{ mode = $mode; cls = $cls; build = ''; started = $begun.ToString('yyyy-MM-dd HH:mm'); finished = $false; timeUp = $false; seconds = 0; level = 1; cheats = 0; walking = 0; fighting = 0; resting = 0; legs = @(); issues = @(); fights = @(); levels = @(); deaths = @() } | ConvertTo-Json)) }
    }
    $r = Read-Run $json
    if ($over -and @($r.legs).Count) { $over.at = $r.seconds; $over.leg = @($r.legs)[-1].title }
    $done = $r.finished -or $r.timeUp
    if ($server.HasExited -and -not $over) { $serverDied = $true }
  }
  finally {
    # Only the two programs started above.
    if ($client -and -not $client.HasExited) { Stop-Process -Id $client.Id -Force -ErrorAction SilentlyContinue }
    if ($server -and -not $server.HasExited) { Stop-Process -Id $server.Id -Force -ErrorAction SilentlyContinue }
  }
  $code = $null; if ($client.HasExited) { $code = $client.ExitCode }
  $scode = $null; if ($serverDied) { $scode = $server.ExitCode }
  @{ clientDone = [bool]$done; clientExit = $code; froze = [bool]$froze; serverDied = [bool]$serverDied; serverExit = $scode
    clientPeakGB = $peak.client; serverPeakGB = $peak.server; memoryLimitGB = $MemoryLimitGB
    memoryWho = $over.who; memoryGB = $over.gb; memoryAt = $over.at; memoryLeg = $over.leg } | ConvertTo-Json | Set-Content (Join-Path $dir 'end.json')
  Write-Host "Most memory used: client $($peak.client) GB, server $($peak.server) GB (stopped above $MemoryLimitGB GB)."
  Write-Report $dir
}

if ($FromRun) { $file = Write-Report (Resolve-Path $FromRun).Path; if (-not $NoOpen) { Invoke-Item $file }; return }
$classes = @($Class); if ($Class -eq 'both') { $classes = @('inventor', 'warrior') }
foreach ($c in $classes) { $file = Invoke-Run $c; if (-not $NoOpen) { Invoke-Item $file } }
