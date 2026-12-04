@echo off
setlocal
set "PATH=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer;%PATH%"
for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSINSTALL=%%i"
if not defined VSINSTALL exit /b 1
call "%VSINSTALL%\VC\Auxiliary\Build\vcvars64.bat" >nul
if errorlevel 1 exit /b 1
if not exist "%~dp0..\bin" mkdir "%~dp0..\bin"
if not exist "%~dp0..\bin\obj" mkdir "%~dp0..\bin\obj"
pushd "%~dp0..\src\native"
cl /nologo /utf-8 /O2 /MT /c /Tc z80.c /Fo:..\..\bin\obj\z80.obj
if errorlevel 1 goto done
cl /nologo /utf-8 /std:c++17 /O2 /MT /EHsc /LD g850.cpp api.cpp ..\..\bin\obj\z80.obj /Fo:..\..\bin\obj\ /Fe:..\..\bin\g850core.dll /link /INCREMENTAL:NO
:done
set "RESULT=%errorlevel%"
popd
exit /b %RESULT%
