@echo off
setlocal
cd /d "%~dp0"
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%fx%\csc.exe" set "fx=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
"%fx%\csc.exe" /nologo /target:winexe /platform:anycpu /optimize+ /out:CursorSwitch.exe /win32manifest:app.manifest /resource:Window.xaml,CursorSwitch.Window.xaml /r:System.IO.Compression.dll /r:System.Xaml.dll /r:"%fx%\WPF\PresentationFramework.dll" /r:"%fx%\WPF\PresentationCore.dll" /r:"%fx%\WPF\UIAutomationClient.dll" /r:"%fx%\WPF\UIAutomationTypes.dll" /r:"%fx%\WPF\WindowsBase.dll" CursorSwitch.cs Profiles.cs WindowsCursor.cs
exit /b %errorlevel%
