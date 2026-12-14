# 在源码目录或其他工作目录运行此构建脚本。请先退出已打开的助手。
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$folder = Split-Path -Parent $PSScriptRoot
Push-Location -LiteralPath $folder
try {
    & $compiler /nologo /utf8output /target:winexe /platform:x64 /optimize+ /out:"清单特征助手_直读版.exe" 源码\*.cs
    if ($LASTEXITCODE -ne 0) { throw "编译失败" }
} finally { Pop-Location }
