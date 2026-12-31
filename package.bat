@echo off
rem Makes Release\ho-kua-box-mobile-windows-x64.zip for other people. Only the files listed here go in.
cd /d "%~dp0"
set FONTS=..\ho-kua-box\app\web\fonts
if not exist "%FONTS%\OFL.txt" (echo Fonts not found: %FONTS% & pause & exit /b 1)
set OUT=Release\ho-kua-box-mobile
if exist Release rmdir /s /q Release
mkdir %OUT%\web %OUT%\fonts
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /win32icon:ho-kua-box.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:%OUT%\HoKuaBoxMobile.exe src\*.cs || goto fail
for %%f in (app.html README.md ho-kua-box.ico ho-kua-box.png) do copy /y %%f %OUT% >nul || goto fail
copy /y web\* %OUT%\web >nul || goto fail
copy /y "%FONTS%\*.woff2" %OUT%\fonts >nul || goto fail
copy /y "%FONTS%\OFL.txt" %OUT%\fonts >nul || goto fail
"%WINDIR%\System32\tar.exe" -a -c -f Release\ho-kua-box-mobile-windows-x64.zip -C Release ho-kua-box-mobile || goto fail
rmdir /s /q %OUT%
echo Done: Release\ho-kua-box-mobile-windows-x64.zip
pause
exit /b
:fail
echo Packing failed.
pause
exit /b 1
