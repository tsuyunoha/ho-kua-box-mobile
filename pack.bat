@echo off
rem Makes dist\HoKuaBoxMobile.zip for other people: program, phone page, icons, README and fonts. No personal files.
cd /d "%~dp0"
set FONTS=..\ho-kua-box\app\web\fonts
if not exist "%FONTS%\OFL.txt" (echo Fonts not found: %FONTS% & exit /b 1)
if exist dist rd /s /q dist
mkdir dist\files\web dist\files\fonts
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /win32icon:ho-kua-box.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:dist\files\HoKuaBoxMobile.exe src\*.cs || exit /b 1
for %%f in (app.html README.md ho-kua-box.ico ho-kua-box.png) do copy /y %%f dist\files >nul || exit /b 1
copy /y web\* dist\files\web >nul || exit /b 1
copy /y "%FONTS%\*.woff2" dist\files\fonts >nul || exit /b 1
copy /y "%FONTS%\OFL.txt" dist\files\fonts >nul || exit /b 1
"%WINDIR%\System32\tar.exe" -a -c -f dist\HoKuaBoxMobile.zip -C dist\files HoKuaBoxMobile.exe app.html README.md ho-kua-box.ico ho-kua-box.png web fonts || exit /b 1
rd /s /q dist\files
echo Done: dist\HoKuaBoxMobile.zip
