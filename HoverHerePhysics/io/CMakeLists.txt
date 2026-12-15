add_library(hoverhere_io STATIC
    include/hoverhere/io/number_text.hpp
    include/hoverhere/io/param_loader.hpp
    include/hoverhere/io/param_writer.hpp
    src/number_text.cpp
    src/param_loader.cpp
    src/param_writer.cpp)
add_library(hoverhere::io ALIAS hoverhere_io)

target_include_directories(hoverhere_io PUBLIC include)
target_link_libraries(hoverhere_io
    PUBLIC hoverhere::physics
    PRIVATE hoverhere::pugixml hoverhere::warnings)
