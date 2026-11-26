@echo off
cd /d "%~dp0"
set "DOTNET_EXE=%~dp0.dotnet\dotnet.exe"
if not exist "%DOTNET_EXE%" set "DOTNET_EXE=dotnet"
start "" "%DOTNET_EXE%" "%~dp0TodoDeskWpf\bin\Release\net8.0-windows\TodoDeskWpf.dll"
