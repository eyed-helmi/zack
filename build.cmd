@echo off
rem Builds with the compiler that ships with Windows, nothing to install.
setlocal
cd /d "%~dp0"
set MSBUILD=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\MSBuild.exe

call :build Tests || exit /b 1
src\Tests\bin\Tests.exe || exit /b 1
call :build Zack || exit /b 1
call :build Setup || exit /b 1

echo.
echo Done: dist\ZackSetup.exe
exit /b 0

:build
"%MSBUILD%" src\%1\%1.csproj /nologo /verbosity:minimal
exit /b %errorlevel%
