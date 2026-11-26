@echo off
setlocal
cd /d "%~dp0"

set "OUTPUT_DIR=%~dp0release\单文件EXE发布"
if not exist "%OUTPUT_DIR%" mkdir "%OUTPUT_DIR%"

set "DOTNET_EXE=%~dp0.dotnet\dotnet.exe"
if not exist "%DOTNET_EXE%" (
  set "DOTNET_EXE=dotnet"
  where dotnet >nul 2>&1
  if errorlevel 1 (
    echo.
    echo .NET 8 SDK was not found. Install .NET 8 SDK or place it in .dotnet.
    exit /b 1
  )
)

rem 只清理上一次生成的产物，保留本目录里的发布脚本和说明。
del /q "%OUTPUT_DIR%\TodoDeskWpf.exe" 2>nul
del /q "%OUTPUT_DIR%\桌面待办.exe" 2>nul
del /q "%OUTPUT_DIR%\TodoDeskWpf.pdb" 2>nul
del /q "%OUTPUT_DIR%\桌面待办-单文件版.zip" 2>nul

if exist "%OUTPUT_DIR%\TodoDeskWpf.exe" (
  echo.
  echo Cannot replace the previous EXE. Close the running app and try again.
  exit /b 1
)
if exist "%OUTPUT_DIR%\桌面待办.exe" (
  echo.
  echo Cannot replace the previous EXE. Close the running app and try again.
  exit /b 1
)

echo Publishing self-contained single-file EXE...
"%DOTNET_EXE%" restore ".\TodoDeskWpf\TodoDeskWpf.csproj" -r win-x64
if errorlevel 1 (
  echo.
  echo Restore failed.
  exit /b 1
)

"%DOTNET_EXE%" publish ".\TodoDeskWpf\TodoDeskWpf.csproj" ^
  -c Release ^
  -r win-x64 ^
  --self-contained true ^
  --no-restore ^
  /p:PublishSingleFile=true ^
  /p:IncludeNativeLibrariesForSelfExtract=true ^
  /p:EnableCompressionInSingleFile=true ^
  -o "%OUTPUT_DIR%"

if errorlevel 1 (
  echo.
  echo Publish failed.
  exit /b 1
)

if not exist "%OUTPUT_DIR%\TodoDeskWpf.exe" (
  echo.
  echo Publish failed: TodoDeskWpf.exe was not generated.
  exit /b 1
)

ren "%OUTPUT_DIR%\TodoDeskWpf.exe" "桌面待办.exe"
if not exist "%OUTPUT_DIR%\桌面待办.exe" (
  echo.
  echo Publish failed: the generated EXE could not be renamed.
  exit /b 1
)
if exist "%OUTPUT_DIR%\TodoDeskWpf.pdb" del /q "%OUTPUT_DIR%\TodoDeskWpf.pdb"

powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$ErrorActionPreference='Stop'; Compress-Archive -LiteralPath '%OUTPUT_DIR%\桌面待办.exe' -DestinationPath '%OUTPUT_DIR%\桌面待办-单文件版.zip' -CompressionLevel Optimal -Force"
if errorlevel 1 (
  echo.
  echo ZIP creation failed.
  exit /b 1
)
if not exist "%OUTPUT_DIR%\桌面待办-单文件版.zip" (
  echo.
  echo ZIP creation failed: the archive was not generated.
  exit /b 1
)

echo.
echo Publish completed:
echo %OUTPUT_DIR%
echo.
echo Send this file to others:
echo %OUTPUT_DIR%\桌面待办.exe
echo %OUTPUT_DIR%\桌面待办-单文件版.zip
endlocal
