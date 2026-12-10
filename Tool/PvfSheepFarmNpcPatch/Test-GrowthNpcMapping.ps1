param(
    [Parameter(Mandatory = $true)][string] $Archive,
    [string] $Probe = (Join-Path $PSScriptRoot '../PvfProbe/bin/Debug/net10.0/PvfProbe.dll')
)

$ErrorActionPreference = 'Stop'
$probePath = (Resolve-Path -LiteralPath $Probe).Path
$previousArchive = $env:PVF_ARCHIVE_PATH
$env:PVF_ARCHIVE_PATH = (Resolve-Path -LiteralPath $Archive).Path
try {
    $farm = (& dotnet $probePath dump 'event/farmevent.evt' 2000) -join "`n"
    if ($LASTEXITCODE -ne 0) { throw 'Could not read farm event.' }
    $animals = [regex]::Match($farm, '(?s)\[farm animal npc index\]\s*(.*?)\s*\[/farm animal npc index\]')
    if (!$animals.Success -or ($animals.Groups[1].Value -replace '\s+', ' ') -ne ((3059..3068) -join ' ')) {
        throw 'Farm animal slots must use the native 3059 through 3068 identities, not the reserved 3039 constructor.'
    }

    $index = (& dotnet $probePath dump 'npc/npc.lst' 60000) -join ' '
    if ($LASTEXITCODE -ne 0) { throw 'Could not read NPC index.' }
    foreach ($id in (@(3039) + (3059..3068))) {
        $entry = [regex]::Matches($index, "(?i)(?<!\S)$id\s+([^\s]+\.npc)(?!\S)")
        if ($entry.Count -ne 1 -or $entry[0].Groups[1].Value -ine 'event_npc_sheepfarmsheep.npc') {
            throw "Expected exactly one registered sheep script for NPC $id."
        }
    }

    $sheep = (& dotnet $probePath dump 'npc/event_npc_sheepfarmsheep.npc' 600) -join "`n"
    if ($LASTEXITCODE -ne 0 -or $sheep -notmatch '(?is)\[farm ani\].*?\[/farm ani\]' -or $sheep -notmatch '(?is)\[bring up\]\s+0\b') {
        throw 'Registered sheep script must retain the existing growth interaction and animation definitions.'
    }
    'OK: native farm IDs 3059..3068 resolve to the original sheep script; legacy 3039 remains unchanged.'
}
finally {
    $env:PVF_ARCHIVE_PATH = $previousArchive
}
