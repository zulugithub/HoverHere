@echo off
REM Builds hoverhere.dll (Release), runs the unit tests and copies the DLL and the airfoil polars into the Unity
REM project. WorkflowHelper\7_Build_Physics_DLL.bat does the same and also regenerates the parameter code and
REM configures build\msvc the first time.
cd /d "%~dp0"

echo [1/4] Building MSVC Release...
cmake --build build/msvc --config Release
if errorlevel 1 (
    echo ERROR: the build failed.
    pause
    exit /b 1
)

echo [2/4] Running the unit tests...
ctest --test-dir build/msvc -C Release --output-on-failure
if errorlevel 1 (
    echo ERROR: at least one test failed, the DLL was not copied.
    pause
    exit /b 1
)

echo [3/4] Copying hoverhere.dll to Unity...
copy /Y build\msvc\bin\Release\hoverhere.dll ..\HoverHere\Assets\Plugins\x86_64\hoverhere.dll
if errorlevel 1 (
    echo ERROR: copying failed. Is Unity still open (it locks the DLL)?
    pause
    exit /b 1
)

echo [4/4] Copying the airfoil polars to Unity StreamingAssets...
if not exist ..\HoverHere\Assets\StreamingAssets\AirfoilPolars mkdir ..\HoverHere\Assets\StreamingAssets\AirfoilPolars
if errorlevel 1 (
    echo ERROR: cannot create the AirfoilPolars folder.
    pause
    exit /b 1
)
copy /Y data\airfoil_polars\*.xml ..\HoverHere\Assets\StreamingAssets\AirfoilPolars\
if errorlevel 1 (
    echo ERROR: copying the airfoil polar XML files failed.
    pause
    exit /b 1
)

echo Done. The new hoverhere.dll is in the Unity project.
pause
