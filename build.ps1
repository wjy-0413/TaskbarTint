$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $root
try {
    Write-Host "编译 TaskbarTint ..." -ForegroundColor Cyan
    dotnet build '.\TaskbarTint.csproj' -c Release -nologo -v:minimal
    if ($LASTEXITCODE -ne 0) {
        throw "编译失败（exit $LASTEXITCODE）"
    }

    $exe = Join-Path $root 'bin\Release\net48\TaskbarTint.exe'
    if (-not (Test-Path $exe)) {
        throw "没有找到输出文件：$exe"
    }

    $size = [math]::Round((Get-Item $exe).Length / 1KB, 1)
    Write-Host "编译完成：$exe（$size KB）" -ForegroundColor Green
}
finally {
    Pop-Location
}
