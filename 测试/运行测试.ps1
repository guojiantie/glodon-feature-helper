$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path ([IO.Path]::GetTempPath()) ('feature-reader-' + [guid]::NewGuid().ToString('N') + '.exe')
try {
    & $compiler /nologo /target:exe /platform:x64 /out:$out (Join-Path $root '源码\Model.cs') (Join-Path $PSScriptRoot '解析测试.cs')
    if ($LASTEXITCODE -ne 0) { throw '测试编译失败' }
    & $out
    if ($LASTEXITCODE -ne 0) { throw '测试未通过' }
} finally {
    if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out }
}
