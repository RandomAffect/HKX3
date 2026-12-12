# SPDX-License-Identifier: GPL-3.0-only

cmake_minimum_required(VERSION 3.20)
project(HKX3Jolt LANGUAGES C CXX)

string(TOLOWER "${CMAKE_SYSTEM_PROCESSOR}" processor)
if(NOT processor MATCHES "^(x86_64|amd64|x64)$" OR NOT CMAKE_SIZEOF_VOID_P EQUAL 8)
    message(FATAL_ERROR "The packaged Jolt runtime requires x86-64.")
endif()
if(CMAKE_SYSTEM_NAME STREQUAL "Linux" AND CMAKE_CXX_COMPILER_ID MATCHES "^(GNU|Clang)$")
    set(platform linux-x86-64)
    set(library_filename libhkx3_jolt.so)
elseif(CMAKE_SYSTEM_NAME STREQUAL "Windows" AND (MSVC OR (MINGW AND CMAKE_CXX_COMPILER_ID STREQUAL "GNU")))
    set(platform windows-x86-64)
    set(library_filename hkx3_jolt.dll)
else()
    message(FATAL_ERROR "Use GCC or Clang for Linux x86-64, or MSVC or MinGW-w64 GCC for Windows x86-64.")
endif()
if(CMAKE_CONFIGURATION_TYPES)
    message(FATAL_ERROR "Use a single-configuration generator for the Jolt runtime build record.")
endif()
if(NOT CMAKE_BUILD_TYPE)
    set(CMAKE_BUILD_TYPE Release CACHE STRING "Native adapter build type" FORCE)
endif()

find_package(Git REQUIRED)
file(REAL_PATH "${CMAKE_CURRENT_SOURCE_DIR}/../../.." repository)
set(jolt_source "${repository}/Third-Part/JoltPhysics")
if(NOT EXISTS "${jolt_source}/Build/CMakeLists.txt")
    message(FATAL_ERROR "Initialize Third-Part/JoltPhysics before configuring the Jolt adapter.")
endif()
file(REAL_PATH "${jolt_source}" resolved_jolt_source)
if(NOT resolved_jolt_source STREQUAL jolt_source)
    message(FATAL_ERROR "The Jolt source must be the in-repository submodule.")
endif()
execute_process(
    COMMAND "${GIT_EXECUTABLE}" -C "${repository}" ls-files --stage -- Third-Part/JoltPhysics
    OUTPUT_VARIABLE gitlink OUTPUT_STRIP_TRAILING_WHITESPACE COMMAND_ERROR_IS_FATAL ANY)
if(NOT gitlink MATCHES "^160000 ([0-9a-f]+) 0[ \t]Third-Part/JoltPhysics$")
    message(FATAL_ERROR "Third-Part/JoltPhysics must be recorded as a gitlink.")
endif()
set(jolt_commit "${CMAKE_MATCH_1}")
execute_process(
    COMMAND "${GIT_EXECUTABLE}" -C "${jolt_source}" rev-parse --show-toplevel
    OUTPUT_VARIABLE submodule_root OUTPUT_STRIP_TRAILING_WHITESPACE COMMAND_ERROR_IS_FATAL ANY)
execute_process(
    COMMAND "${GIT_EXECUTABLE}" -C "${jolt_source}" rev-parse --show-superproject-working-tree
    OUTPUT_VARIABLE superproject OUTPUT_STRIP_TRAILING_WHITESPACE COMMAND_ERROR_IS_FATAL ANY)
execute_process(
    COMMAND "${GIT_EXECUTABLE}" -C "${jolt_source}" rev-parse HEAD
    OUTPUT_VARIABLE submodule_head OUTPUT_STRIP_TRAILING_WHITESPACE COMMAND_ERROR_IS_FATAL ANY)
execute_process(
    COMMAND "${GIT_EXECUTABLE}" -C "${jolt_source}" status --porcelain --untracked-files=no
    OUTPUT_VARIABLE vendor_changes OUTPUT_STRIP_TRAILING_WHITESPACE COMMAND_ERROR_IS_FATAL ANY)
if(NOT submodule_root STREQUAL jolt_source OR NOT superproject STREQUAL repository OR
   NOT submodule_head STREQUAL jolt_commit OR vendor_changes)
    message(FATAL_ERROR "Jolt must be the clean, initialized Third-Part/JoltPhysics submodule at ${jolt_commit}.")
endif()

set(CMAKE_POSITION_INDEPENDENT_CODE ON)
set(CMAKE_CXX_VISIBILITY_PRESET hidden)
set(CMAKE_VISIBILITY_INLINES_HIDDEN ON)
set(CMAKE_INTERPROCEDURAL_OPTIMIZATION OFF)
if(MSVC)
    set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")
    set(isa_options /arch:SSE2)
    set(float_options /fp:precise)
    set(undef_debug /UJPH_DEBUG)
    set(disable_rtti /GR-)
    set(runtime_linkage "static Microsoft C/C++ runtime")
else()
    set(isa_options -march=x86-64 -mtune=generic -mno-sse3 -mno-ssse3 -mno-sse4.1 -mno-sse4.2
        -mno-avx -mno-avx2 -mno-avx512f -mno-bmi -mno-bmi2 -mno-lzcnt -mno-popcnt -mno-f16c -mno-fma)
    set(float_options -fno-fast-math -ffp-contract=off)
    set(undef_debug -UJPH_DEBUG)
    set(disable_rtti -fno-rtti)
    if(MINGW)
        set(runtime_linkage "static GNU C++/compiler/thread runtimes; Windows system C runtime")
    else()
        set(runtime_linkage "host C/C++ runtime")
    endif()
endif()
add_compile_options(${isa_options} ${float_options})
if(WIN32)
    add_compile_definitions(_WIN32_WINNT=0x0A00 WINVER=0x0A00)
endif()
# Catch checked native allocations at the C boundary, including from the static core.
set(jolt_on CPP_EXCEPTIONS_ENABLED CROSS_PLATFORM_DETERMINISTIC)
set(jolt_off JPH_BUILD_SHARED_LIBS GENERATE_DEBUG_SYMBOLS OVERRIDE_CXX_FLAGS
    INTERPROCEDURAL_OPTIMIZATION DOUBLE_PRECISION FLOATING_POINT_EXCEPTIONS_ENABLED
    CPP_RTTI_ENABLED USE_ASSERTS ENABLE_ALL_WARNINGS
    USE_SSE4_1 USE_SSE4_2 USE_AVX USE_AVX2 USE_AVX512 USE_LZCNT USE_TZCNT USE_F16C USE_FMADD
    DEBUG_RENDERER_IN_DEBUG_AND_RELEASE DEBUG_RENDERER_IN_DISTRIBUTION
    PROFILER_IN_DEBUG_AND_RELEASE PROFILER_IN_DISTRIBUTION JPH_USE_EXTERNAL_PROFILE
    TRACK_BROADPHASE_STATS TRACK_NARROWPHASE_STATS JPH_TRACK_SIMULATION_STATS
    ENABLE_OBJECT_STREAM ENABLE_INSTALL DISABLE_CUSTOM_ALLOCATOR
    JPH_USE_DX12 JPH_USE_VK JPH_USE_MTL JPH_USE_CPU_COMPUTE)
set(OBJECT_LAYER_BITS 16 CACHE STRING "Jolt object layer width" FORCE)
foreach(option IN LISTS jolt_on)
    set(${option} ON CACHE BOOL "HKX3 Jolt build option" FORCE)
endforeach()
foreach(option IN LISTS jolt_off)
    set(${option} OFF CACHE BOOL "HKX3 Jolt build option" FORCE)
endforeach()
# Upstream only configures its applications and tests when built as the top-level project.
add_subdirectory("${jolt_source}/Build" "${CMAKE_CURRENT_BINARY_DIR}/jolt-core" EXCLUDE_FROM_ALL)
# Disable upstream debug traps even in adapter Debug builds so failures reach the ABI.
target_compile_options(Jolt PUBLIC "$<$<CONFIG:Debug>:${undef_debug}>")

add_library(hkx3_jolt SHARED hkx3_jolt.cpp hkx3_jolt_angular.cpp hkx3_jolt_motor.cpp)
target_compile_features(hkx3_jolt PRIVATE cxx_std_17)
target_compile_options(hkx3_jolt PRIVATE ${disable_rtti})
target_compile_definitions(hkx3_jolt PRIVATE HKX3_JOLT_BUILD)
target_link_libraries(hkx3_jolt PRIVATE Jolt)
if(WIN32)
    set_target_properties(hkx3_jolt PROPERTIES PREFIX "" WINDOWS_EXPORT_ALL_SYMBOLS OFF
        RUNTIME_OUTPUT_DIRECTORY "${CMAKE_CURRENT_BINARY_DIR}")
    if(MINGW)
        target_link_options(hkx3_jolt PRIVATE -static -static-libgcc -static-libstdc++)
    endif()
else()
    target_link_options(hkx3_jolt PRIVATE
        "LINKER:--no-undefined"
        "LINKER:--version-script=${CMAKE_CURRENT_SOURCE_DIR}/exports.map")
    set_target_properties(hkx3_jolt PROPERTIES
        LIBRARY_OUTPUT_DIRECTORY "${CMAKE_CURRENT_BINARY_DIR}"
        LINK_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/exports.map")
endif()

string(TOUPPER "${CMAKE_BUILD_TYPE}" configuration)
string(JOIN " " isa_flags ${isa_options})
string(JOIN " " float_flags ${float_options})
set(build_record "jolt_version=5.7.0\njolt_commit=${jolt_commit}\n")
string(APPEND build_record "compiler=${CMAKE_CXX_COMPILER_ID} ${CMAKE_CXX_COMPILER_VERSION}\n")
string(APPEND build_record "configuration=${CMAKE_BUILD_TYPE}\nplatform=${platform}\ncpu_baseline=SSE2\n")
string(APPEND build_record "configured_cxx_flags=${CMAKE_CXX_FLAGS} ${CMAKE_CXX_FLAGS_${configuration}}\n")
string(APPEND build_record "cpu_flags=${isa_flags}\nfloat_flags=${float_flags}\n")
string(APPEND build_record "linkage=Jolt static in ${library_filename}; ${runtime_linkage}\n")
string(APPEND build_record "targets=Jolt,hkx3_jolt\nlicense=MIT (Jolt); GPL-3.0-only (HKX3 adapter)\n")
string(APPEND build_record "OBJECT_LAYER_BITS=${OBJECT_LAYER_BITS}\n")
foreach(option IN LISTS jolt_on jolt_off)
    string(APPEND build_record "${option}=${${option}}\n")
endforeach()
file(WRITE "${CMAKE_CURRENT_BINARY_DIR}/jolt-build.txt" "${build_record}")

include(CTest)
if(BUILD_TESTING)
    add_executable(hkx3_jolt_tests test_hkx3_jolt.c)
    add_executable(hkx3_jolt_authored_tests test_hkx3_jolt_authored.c)
    add_executable(hkx3_jolt_angular_tests test_hkx3_jolt_angular.cpp hkx3_jolt_angular.cpp)
    add_executable(hkx3_jolt_motor_tests test_hkx3_jolt_motor.cpp hkx3_jolt_motor.cpp hkx3_jolt_angular.cpp)
    foreach(test_target IN ITEMS hkx3_jolt_angular_tests hkx3_jolt_motor_tests)
        target_compile_features(${test_target} PRIVATE cxx_std_17)
        target_compile_options(${test_target} PRIVATE ${disable_rtti})
        target_link_libraries(${test_target} PRIVATE Jolt)
        if(MINGW)
            target_link_options(${test_target} PRIVATE -static -static-libgcc -static-libstdc++)
        endif()
    endforeach()
    foreach(test_target IN ITEMS hkx3_jolt_tests hkx3_jolt_authored_tests)
        target_compile_features(${test_target} PRIVATE c_std_11)
        target_link_libraries(${test_target} PRIVATE hkx3_jolt)
        if(UNIX)
            target_link_libraries(${test_target} PRIVATE m)
        elseif(MINGW)
            target_link_options(${test_target} PRIVATE -static -static-libgcc)
        endif()
    endforeach()
    add_test(NAME hkx3_jolt_abi COMMAND hkx3_jolt_tests)
    add_test(NAME hkx3_jolt_authored COMMAND hkx3_jolt_authored_tests)
    add_test(NAME hkx3_jolt_angular COMMAND hkx3_jolt_angular_tests)
    add_test(NAME hkx3_jolt_motor COMMAND hkx3_jolt_motor_tests)
endif()
