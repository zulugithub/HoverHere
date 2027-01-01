build\msvc\bin\Release\hoverhere_headless_test.exe airfoil --heli ..\HoverHere\Assets\StreamingAssets\Helicopters\Logo600SE_V3\Logo600SE_V3_parameter_file.xml --out out\airfoil.csv

py -3 tools\headless\plot_airfoil.py out\airfoil.csv