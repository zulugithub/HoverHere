# Schema tooling (lint, up-to-date check, regeneration). The generated C++/C# sources are checked in, so building does not
# need Python; the checks below run when Python 3 with PyYAML is available.
set(Python3_FIND_STRATEGY LOCATION)
find_package(Python3 COMPONENTS Interpreter QUIET)

set(_hoverhere_have_yaml FALSE)
if(Python3_FOUND)
    execute_process(COMMAND "${Python3_EXECUTABLE}" -c "import yaml"
        RESULT_VARIABLE _yaml_result OUTPUT_QUIET ERROR_QUIET)
    if(_yaml_result EQUAL 0)
        set(_hoverhere_have_yaml TRUE)
    endif()
endif()

if(_hoverhere_have_yaml)
    set(_generator "${CMAKE_CURRENT_SOURCE_DIR}/tools/generate_params.py")
    add_custom_target(hoverhere_generate_params
        COMMAND "${Python3_EXECUTABLE}" "${_generator}" generate
        COMMENT "Generating the parameter structs from schema/*.yaml"
        VERBATIM)
    if(HOVERHERE_BUILD_TESTS)
        add_test(NAME schema_lint COMMAND "${Python3_EXECUTABLE}" "${_generator}" lint)
        add_test(NAME schema_lint_selftest COMMAND "${Python3_EXECUTABLE}" "${CMAKE_CURRENT_SOURCE_DIR}/tools/test_schema_lint.py")
        add_test(NAME schema_up_to_date COMMAND "${Python3_EXECUTABLE}" "${_generator}" check)
    endif()
    message(STATUS "Schema tools: ${Python3_EXECUTABLE}")
else()
    message(STATUS "Schema tools: Python 3 with PyYAML not found, the schema_lint / schema_up_to_date tests and the "
                   "hoverhere_generate_params target are disabled (pip install pyyaml)")
endif()
