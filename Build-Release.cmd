@echo off
setlocal
pushd "%~dp0"
dotnet build QoLster.csproj -c Release
set "rc=%ERRORLEVEL%"
if "%rc%"=="0" echo Install and update ZIPs: "%CD%\Updates"
popd
exit /b %rc%
