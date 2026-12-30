# Run in a separate PowerShell process so its assembly lock is released afterwards.
$ErrorActionPreference = 'Stop'
$OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$exe = (Resolve-Path (Join-Path $PSScriptRoot '..\release\Windows-x64\Chord Namer.exe')).Path
$recognize = [Reflection.Assembly]::LoadFile($exe).GetType('Core').GetMethod('Recognize')
& {
    for ($bass = 0; $bass -lt 12; $bass++) {
        for ($mask = 0; $mask -lt 2048; $mask++) {
            [int[]]$notes = @(48 + $bass)
            for ($i = 0; $i -lt 11; $i++) {
                if ($mask -band (1 -shl $i)) { $notes += 49 + $bass + $i }
            }
            $r = $recognize.Invoke($null, @($notes, $false, 'auto'))
            (@(($notes -join ','), $r.Name) + $r.Candidates.ToArray()) -join '|'
        }
    }
} | node (Join-Path $PSScriptRoot 'compare.cjs')
exit $LASTEXITCODE
