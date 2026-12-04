@echo off
setlocal
set "PATH=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer;%PATH%"
for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSINSTALL=%%i"
call "%VSINSTALL%\VC\Auxiliary\Build\vcvars64.bat" >nul
pushd "%~dp0..\tests"
cl /nologo /utf-8 /std:c++17 /O2 /EHsc probe_basic.cpp ..\src\native\g850.cpp ..\bin\obj\z80.obj /Fo:..\bin\obj\ /Fe:..\bin\probe_basic.exe >nul
set "RESULT=%errorlevel%"
popd
exit /b %RESULT%
