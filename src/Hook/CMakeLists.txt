cmake_minimum_required(VERSION 3.22)
project(HMA_Hook LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

if(MSVC)
    set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")
endif()

add_library(dinput8 SHARED
    dllmain.cpp
    aob_scanner.cpp
    inline_hook.cpp
)

target_compile_definitions(dinput8 PRIVATE
    WIN32_LEAN_AND_MEAN
    NOMINMAX
    UNICODE
    _UNICODE
)

if(MSVC)
    target_compile_options(dinput8 PRIVATE /W4 /WX)
endif()

set_target_properties(dinput8 PROPERTIES
    OUTPUT_NAME "dinput8"
    PREFIX ""
    SUFFIX ".dll"
)

add_executable(hook_tests
    ../../tests/hook_logic_test.cpp
    aob_scanner.cpp
    inline_hook.cpp
)

target_include_directories(hook_tests PRIVATE .)
if(MSVC)
    target_compile_options(hook_tests PRIVATE /W4 /WX)
endif()
