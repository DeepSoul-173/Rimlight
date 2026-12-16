@echo off
setlocal
cd /d "%~dp0"
if not exist bin\Rimlight.exe call build.cmd
if not exist bin\Rimlight.exe exit /b 1
if not exist test-output mkdir test-output
pushd test-output
start "" /wait "..\bin\Rimlight.exe" --check
set "code=%errorlevel%"
type check.log
popd
exit /b %code%
