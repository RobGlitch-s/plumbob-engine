cmake_minimum_required(VERSION 3.24)
project(DescriptorHeapTest LANGUAGES C)

find_package(SDL3 REQUIRED CONFIG PATHS "${SDL3_DIR}" "${SDL3_DIR}/cmake" NO_DEFAULT_PATH)
add_executable(DescriptorHeapTest DescriptorHeapTest.c)
target_link_libraries(DescriptorHeapTest PRIVATE SDL3::SDL3)
