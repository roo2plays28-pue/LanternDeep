@echo off
cd /d "%~dp0"
if not exist SDL3.dll powershell -NoProfile -Command "$d = Get-ChildItem $env:USERPROFILE\Documents,$env:USERPROFILE\Downloads -Recurse -Filter SDL3.dll -ErrorAction SilentlyContinue | Where-Object DirectoryName -like '*x64' | Select-Object -First 1; if ($d) { Copy-Item (Join-Path $d.DirectoryName '*.dll') . }"
if not exist SDL3.dll (
  echo Could not find SDL3.dll. Copy the files from your fnalibs x64 folder into this folder.
  pause
  exit /b
)
dotnet Lanterndeep.dll
if errorlevel 1 pause
