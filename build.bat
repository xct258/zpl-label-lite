@echo off
chcp 65001 >nul
setlocal

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo [错误] 未找到 .NET Framework C# 编译器。
  echo 请确认系统已启用 .NET Framework 4.x。
  pause
  exit /b 1
)

if not exist dist mkdir dist

"%CSC%" /nologo /codepage:65001 /target:winexe /optimize+ ^
  /out:dist\ZplLabelLite.exe ^
  /win32icon:icon.ico ^
  /r:System.Windows.Forms.dll ^
  /r:System.Drawing.dll ^
  /r:System.Web.Extensions.dll ^
  Code128.cs QrCode.cs LabelRenderer.cs Ui.cs Templates.cs TemplateDialog.cs MainForm.cs Program.cs

if errorlevel 1 (
  echo.
  echo [错误] 编译失败。
  pause
  exit /b 1
)

echo.
echo 已生成 dist\ZplLabelLite.exe
dir dist\ZplLabelLite.exe
pause
