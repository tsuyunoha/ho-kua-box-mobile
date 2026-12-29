@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /win32icon:ho-kua-box.ico /r:System.Management.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:HoKuaBoxMobile.exe Ho-kua-box-mobile.cs
if errorlevel 1 (pause) else (
if exist Ho-kua-box-mobile.exe del Ho-kua-box-mobile.exe
start "" HoKuaBoxMobile.exe
)
