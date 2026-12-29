@echo off
setlocal
title Publish SAPI Link for Google TTS
set R=ilyaru91/google-sapi
where gh >nul 2>nul
if errorlevel 1 (
  echo ERROR: the program gh is not installed. Run: winget install GitHub.cli
  goto end
)
set OLD=
for /f %%i in ('gh run list -R %R% -w publish.yml -L 1 --json databaseId --jq .[0].databaseId') do set OLD=%%i
echo Publishing. Please wait about a minute.
gh workflow run publish.yml -R %R% --ref main >nul
if errorlevel 1 (
  echo ERROR: GitHub did not accept the request. If you are not signed in, run: gh auth login
  goto end
)
set N=0
:wait
set /a N+=1
if %N% gtr 60 (
  echo ERROR: no answer for five minutes. Look at https://github.com/%R%/actions
  goto end
)
ping -n 6 127.0.0.1 >nul
set ID=
set S=
for /f "tokens=1,2" %%i in ('gh run list -R %R% -w publish.yml -L 1 --json databaseId^,status^,conclusion --jq ".[0]|[.databaseId,.status+.conclusion]|@tsv"') do (
  set ID=%%i
  set S=%%j
)
if "%ID%"=="%OLD%" goto wait
if "%S%"=="completedsuccess" goto good
if not "%S:~0,9%"=="completed" goto wait
echo NOT PUBLISHED. The reason:
gh run view %ID% -R %R% --log-failed | findstr /L /C:"##[error]"
goto end
:good
echo DONE. The new version is published:
gh release view -R %R% --json url --jq .url
:end
echo.
pause
