# Python 3.10+; Windows PowerShell 5.1 and PowerShell 7. No global settings changed.
$ErrorActionPreference = 'Stop'
try {
    & python -B -X utf8 "$PSScriptRoot/Codex/unity_check.py" @args
    exit $LASTEXITCODE
} catch {
    [Console]::Error.WriteLine("unity-check: " + $_.Exception.Message)
    exit 126
}
