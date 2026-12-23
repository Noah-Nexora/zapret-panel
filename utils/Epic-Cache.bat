@echo off
setlocal
chcp 65001 >nul
set "exe=C:\Program Files (x86)\Epic Games\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe"
set "dir=%LOCALAPPDATA%\EpicGamesLauncher\Saved\webcache_4430"
if not exist "%exe%" goto fail
if not exist "%dir%\Cache\" goto fail
if not exist "%dir%\Code Cache\" goto fail
for %%P in (EpicGamesLauncher.exe EpicWebHelper.exe) do (
 tasklist /FI "IMAGENAME eq %%P" /NH | findstr /I /L "%%P" >nul
 if not errorlevel 1 goto running
)
if /i "%~1"=="check" exit /b 0
set "tag=%RANDOM%-%RANDOM%"
ren "%dir%\Cache" "Cache.old-%tag%" || goto fail
ren "%dir%\Code Cache" "Code Cache.old-%tag%" || goto rollback
start "" /D "C:\Program Files (x86)\Epic Games\Launcher\Portal\Binaries\Win64" "%exe%"
exit /b 0
:rollback
ren "%dir%\Cache.old-%tag%" "Cache"
:fail
echo Не удалось обновить кэш. Проверьте папку Epic.
pause
exit /b 1
:running
echo Сначала выйдите из Epic Games через значок в трее.
if /i not "%~1"=="check" pause
exit /b 2
