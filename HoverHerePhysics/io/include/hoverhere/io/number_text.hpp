#pragma once

#include <string>
#include <string_view>

// Text <-> double for the parameter files: always '.' as decimal point, whatever LC_NUMERIC the host process has (Mono / Unity on Linux
// and macOS may run in a decimal comma locale).
namespace hoverhere::io {

// Shortest text that reads back to the same double. `v` has to be finite.
[[nodiscard]] std::string format_real(double v);

// Reads a complete number: [-]digits[.digits][e[+-]digits] (no spaces, no sign '+', no hex, no inf / nan). False for anything else or when the
// value is not finite.
[[nodiscard]] bool parse_real(std::string_view text, double& out);

// The implementation for standard libraries without floating point std::to_chars / std::from_chars (libc++ before LLVM 20, old toolchains).
// It is compiled everywhere so that it can be tested; format_real / parse_real use it only when the standard library has no charconv.
[[nodiscard]] std::string format_real_portable(double v);
[[nodiscard]] bool parse_real_portable(std::string_view text, double& out);

}  // namespace hoverhere::io
