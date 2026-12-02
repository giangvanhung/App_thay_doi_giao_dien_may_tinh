@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist dist mkdir dist
"%CSC%" /nologo /optimize+ /platform:x86 /target:winexe /out:dist\WaveDock-v40.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:Microsoft.CSharp.dll src\WaveDock.cs src\Launcher.cs src\StartupSettings.cs src\SystemBar.cs
exit /b %ERRORLEVEL%
