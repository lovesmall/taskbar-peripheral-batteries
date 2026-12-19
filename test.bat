@echo off
rem Builds the app's sources together with tests\*.cs into Tests.exe and runs it.
rem The exit code is 1 when the build or any test fails.
setlocal
set ROOT=%~dp0

"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /platform:anycpu /codepage:65001 ^
  /main:TaskbarLogiBattery.Tests.Runner /out:"%ROOT%Tests.exe" ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll ^
  "%ROOT%src\*.cs" "%ROOT%tests\*.cs"
if errorlevel 1 exit /b 1

"%ROOT%Tests.exe"
exit /b %errorlevel%
