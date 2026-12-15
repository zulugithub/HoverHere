#include "hoverhere/io/number_text.hpp"

#include <charconv>
#include <clocale>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <system_error>
#include <version>

namespace hoverhere::io {
namespace {

constexpr bool is_digit(const char c) noexcept
{
    return c >= '0' && c <= '9';
}

// The syntax std::from_chars accepts for general floating point format, without inf / nan.
bool has_plain_number_syntax(const std::string_view s) noexcept
{
    std::size_t i = 0;
    const auto digits = [&] {
        const std::size_t first = i;
        while (i < s.size() && is_digit(s[i])) {
            ++i;
        }
        return i - first;
    };
    if (i < s.size() && s[i] == '-') {
        ++i;
    }
    std::size_t mantissa = digits();
    if (i < s.size() && s[i] == '.') {
        ++i;
        mantissa += digits();
    }
    if (mantissa == 0) {
        return false;
    }
    if (i < s.size() && (s[i] == 'e' || s[i] == 'E')) {
        ++i;
        if (i < s.size() && (s[i] == '+' || s[i] == '-')) {
            ++i;
        }
        if (digits() == 0) {
            return false;
        }
    }
    return i == s.size();
}

// The decimal point the C library uses for printf and strtod at the moment.
std::string locale_decimal_point()
{
    const std::lconv* const conv = std::localeconv();
    return conv != nullptr && conv->decimal_point != nullptr && conv->decimal_point[0] != '\0' ? std::string(conv->decimal_point) : std::string(".");
}

}  // namespace

bool parse_real_portable(const std::string_view text, double& out)
{
    if (!has_plain_number_syntax(text)) {
        return false;
    }
    // strtod reads the decimal point of the current locale: hand it that one
    std::string copy(text);
    const std::size_t dot = copy.find('.');
    if (dot != std::string::npos) {
        copy.replace(dot, 1, locale_decimal_point());
    }
    char* end = nullptr;
    const double value = std::strtod(copy.c_str(), &end);
    if (end != copy.c_str() + copy.size() || !std::isfinite(value)) {
        return false;
    }
    out = value;
    return true;
}

std::string format_real_portable(const double v)
{
    const std::string point = locale_decimal_point();
    std::string text;
    for (const int digits : {15, 16, 17}) {
        char buffer[64];
        std::snprintf(buffer, sizeof buffer, "%.*g", digits, v);
        text = buffer;
        if (point != ".") {
            const std::size_t at = text.find(point);
            if (at != std::string::npos) {
                text.replace(at, point.size(), ".");
            }
        }
        double back = 0;
        if (parse_real_portable(text, back) && back == v) {
            break;
        }
    }
    return text;
}

#if defined(__cpp_lib_to_chars) && __cpp_lib_to_chars >= 201611L
std::string format_real(const double v)
{
    char buffer[64];
    const auto [end, ec] = std::to_chars(buffer, buffer + sizeof buffer, v);
    return ec == std::errc{} ? std::string(buffer, end) : std::string("0");
}

bool parse_real(const std::string_view text, double& out)
{
    if (text.empty()) {
        return false;
    }
    double value = 0;
    const auto [end, ec] = std::from_chars(text.data(), text.data() + text.size(), value);
    if (ec != std::errc{} || end != text.data() + text.size() || !std::isfinite(value)) {
        return false;
    }
    out = value;
    return true;
}
#else
std::string format_real(const double v)
{
    return format_real_portable(v);
}

bool parse_real(const std::string_view text, double& out)
{
    return parse_real_portable(text, out);
}
#endif

}  // namespace hoverhere::io
