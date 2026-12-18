@echo off
setlocal
cd /d "%~dp0"
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "MD=%WINDIR%\System32\WinMetadata"
set "OUT=bin"
if /i "%~1"=="preview" set "OUT=test-output"
if not exist "%OUT%" mkdir "%OUT%"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File webview.ps1 -OutputDir "%OUT%"
if errorlevel 1 exit /b 1
"%FW%\csc.exe" /nologo /target:winexe /platform:x64 /unsafe /optimize+ /utf8output /codepage:65001 /out:%OUT%\Rimlight.exe /win32manifest:app.manifest /win32icon:assets\Rimlight.ico ^
 /lib:"%FW%\WPF","%MD%" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll ^
 /r:System.Net.Http.dll,System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.InteropServices.WindowsRuntime.dll ^
 /r:Windows.Foundation.winmd,Windows.Graphics.winmd,Windows.Media.winmd,Windows.Storage.winmd ^
 /r:%OUT%\Microsoft.Web.WebView2.Core.dll,%OUT%\Microsoft.Web.WebView2.Wpf.dll ^
 /resource:src\Embed.html,Embed.html /resource:src\Stage.xaml,Stage.xaml /resource:src\Panel.xaml,Panel.xaml src\*.cs
if errorlevel 1 exit /b 1
echo Built %CD%\%OUT%\Rimlight.exe
