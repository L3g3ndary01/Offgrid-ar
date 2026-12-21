@echo off
setlocal
rem Builds Builds\Android\OFFGRID_AR.apk from the command line (Windows).
rem Needs Unity 6000.3 with Android Build Support (SDK, NDK, OpenJDK).
rem If Unity is installed in another place or version, set UNITY first:
rem   set UNITY=C:\Program Files\Unity\Hub\Editor\6000.3.0f1\Editor\Unity.exe

if "%UNITY%"=="" set "UNITY=C:\Program Files\Unity\Hub\Editor\6000.3.0f1\Editor\Unity.exe"
if not exist "%UNITY%" (
  echo Unity not found at "%UNITY%"
  echo Set UNITY to your Unity.exe path and run this file again.
  exit /b 1
)

set "ROOT=%~dp0.."
if not exist "%ROOT%\Builds\Android" mkdir "%ROOT%\Builds\Android"

"%UNITY%" -batchmode -quit -projectPath "%ROOT%" -executeMethod Offgrid.EditorTools.OffgridProjectBuilder.BuildAndroidFromCli -logFile "%ROOT%\Builds\Android\build.log"
if errorlevel 1 (
  echo Build failed. Read Builds\Android\build.log for the errors.
  exit /b 1
)

echo APK ready: %ROOT%\Builds\Android\OFFGRID_AR.apk
exit /b 0
