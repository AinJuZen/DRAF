# Run scripts/build.ps1 first. Each invocation uses a fresh temporary task.
param([string]$Exe = "$PSScriptRoot\..\dist\DRAF.exe")
$ErrorActionPreference = 'Stop'
$desk = [Reflection.Assembly]::LoadFrom((Resolve-Path $Exe).Path).GetType('YanFu.Desk')
$scan = $desk.GetMethod('Scan', [type[]]@([string], [bool]))
$root = Join-Path ([IO.Path]::GetTempPath()) ("draf-outbox-" + [guid]::NewGuid().ToString('N'))
$cell = "$root\agents\test"
$utf8 = [Text.UTF8Encoding]::new($false)

function Assert-TicketStatus([string]$expected) {
    $rows = $scan.Invoke($null, [object[]]@([string]$root, $false))
    if ($rows.Count -ne 1 -or $rows[0].Status -ne $expected) {
        throw "Expected one ticket with status $expected, got $($rows.Status -join ', ')"
    }
}

try {
    [IO.Directory]::CreateDirectory("$cell\inbox\在做") | Out-Null
    [IO.Directory]::CreateDirectory("$cell\outbox") | Out-Null
    $name = 'YF-20260101-001.md'
    [IO.File]::WriteAllText("$cell\inbox\$name", '派: 主管', $utf8)
    [IO.File]::WriteAllText("$cell\outbox\$name", '状态：已完成', $utf8)
    Assert-TicketStatus '地址没写'

    $output = "$root\result.txt"
    [IO.File]::WriteAllText("$cell\outbox\$name", "东西在哪：$output", $utf8)
    Assert-TicketStatus '地址失效'
    [IO.File]::WriteAllText($output, '', $utf8)
    Assert-TicketStatus '产物为空'
    [IO.File]::WriteAllText($output, 'ok', $utf8)
    Assert-TicketStatus '已完成'

    [IO.File]::Copy("$cell\inbox\$name", "$cell\inbox\在做\$name")
    Assert-TicketStatus '撞号'
    Write-Output 'Outbox checks passed.'
} finally {
    if ((Split-Path $root -Leaf) -match '^draf-outbox-[a-f0-9]{32}$' -and
        (Split-Path $root -Parent) -eq [IO.Path]::GetTempPath().TrimEnd('\')) {
        Remove-Item -LiteralPath $root -Recurse -Force
    }
}
