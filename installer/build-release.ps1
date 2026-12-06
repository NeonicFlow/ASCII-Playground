$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent $PSScriptRoot
Push-Location $Root

try {
    Write-Host "[1/3] Running unit tests..."
    dotnet test ASCIIStudio.slnx -c Release
    if ($LASTEXITCODE -ne 0) { throw "Tests failed." }

    Write-Host "[2/3] Publishing self-contained single-file ASCIIPlayground.exe..."
    Stop-Process -Name "ASCIIPlayground" -Force -ErrorAction SilentlyContinue
    Stop-Process -Name "ASCIIPlayground-Setup" -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 300
    if (Test-Path "dist\portable\ASCIIPlayground.exe") { Remove-Item "dist\portable\ASCIIPlayground.exe" -Force }
    dotnet publish "src\ASCIIStudio.UI\ASCIIStudio.UI.csproj" -p:PublishProfile=Win64SingleFile
    if ($LASTEXITCODE -ne 0) { throw "Portable publish failed." }

    Write-Host "[3/3] Building ASCIIPlayground-Setup.exe..."
    if (Test-Path "dist\setup\ASCIIPlayground-Setup.exe") { Remove-Item "dist\setup\ASCIIPlayground-Setup.exe" -Force }
    dotnet publish "src\ASCIIStudio.Setup\ASCIIStudio.Setup.csproj" -c Release -o "dist\setup"
    if ($LASTEXITCODE -ne 0) { throw "Setup build failed." }
    Remove-Item "dist\setup\ASCIIPlayground-Setup.exe.config" -ErrorAction SilentlyContinue

    Write-Host ""
    Write-Host "Build artifacts ready:"
    Get-Item "dist\portable\ASCIIPlayground.exe" | Format-Table Name, @{N="SizeMB";E={[math]::Round($_.Length/1MB,2)}}, FullName
    Get-Item "dist\setup\ASCIIPlayground-Setup.exe" | Format-Table Name, @{N="SizeMB";E={[math]::Round($_.Length/1MB,2)}}, FullName
}
finally {
    Pop-Location
}
