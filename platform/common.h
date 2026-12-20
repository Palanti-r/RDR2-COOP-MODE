#pragma once
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <iostream>
#include <string>
#include <cstdlib>
#include <vector>

using std::string;
inline void emit(string line) {
    for (char& c : line) if (static_cast<unsigned char>(c) < 32) c = ' ';
    std::cout << line << std::endl;
}
inline bool input(string& line) {
    DWORD available = 0;
    line.clear();
    if (!PeekNamedPipe(GetStdHandle(STD_INPUT_HANDLE), nullptr, 0, nullptr, &available, nullptr)) return false;
    return !available || bool(std::getline(std::cin, line));
}
inline string setting(const char* key) {
    auto value = std::getenv(key);
    return value ? value : "";
}
