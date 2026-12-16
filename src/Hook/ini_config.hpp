#pragma once

#include <algorithm>
#include <cctype>
#include <string>
#include <string_view>
#include <unordered_map>

namespace hma::hook {

inline std::string trim(std::string_view sv) {
    size_t start = 0;
    while (start < sv.size() && std::isspace(static_cast<unsigned char>(sv[start]))) {
        ++start;
    }
    size_t end = sv.size();
    while (end > start && std::isspace(static_cast<unsigned char>(sv[end - 1]))) {
        --end;
    }
    return std::string(sv.substr(start, end - start));
}

inline std::string toLowerAscii(std::string_view sv) {
    std::string out(sv);
    std::transform(out.begin(), out.end(), out.begin(), [](unsigned char c) {
        return static_cast<char>(std::tolower(c));
    });
    return out;
}

/// Minimal pure-C++ INI parser supporting [section] and key=value pairs.
class IniConfig {
public:
    bool parse(std::string_view text) {
        entries_.clear();

        // Strip UTF-8 BOM if present.
        if (text.size() >= 3 &&
            static_cast<unsigned char>(text[0]) == 0xEF &&
            static_cast<unsigned char>(text[1]) == 0xBB &&
            static_cast<unsigned char>(text[2]) == 0xBF) {
            text.remove_prefix(3);
        }

        std::string currentSection;
        size_t pos = 0;
        while (pos < text.size()) {
            size_t eol = text.find('\n', pos);
            if (eol == std::string_view::npos) {
                eol = text.size();
            }
            std::string line = trim(text.substr(pos, eol - pos));
            pos = (eol < text.size()) ? (eol + 1) : text.size();

            if (line.empty() || line[0] == ';' || line[0] == '#') {
                continue;
            }
            if (line.front() == '[' && line.back() == ']') {
                currentSection = toLowerAscii(trim(std::string_view(line).substr(1, line.size() - 2)));
                continue;
            }
            const size_t eq = line.find('=');
            if (eq == std::string::npos) {
                continue;
            }
            const std::string key = toLowerAscii(trim(std::string_view(line).substr(0, eq)));
            const std::string val = trim(std::string_view(line).substr(eq + 1));
            if (!key.empty()) {
                entries_[currentSection + "." + key] = val;
            }
        }
        return true;
    }

    std::string getString(std::string_view section, std::string_view key, std::string_view fallback = "") const {
        const std::string fullKey = toLowerAscii(section) + "." + toLowerAscii(key);
        const auto it = entries_.find(fullKey);
        return (it != entries_.end()) ? it->second : std::string(fallback);
    }

    bool getBool(std::string_view section, std::string_view key, bool fallback = false) const {
        const std::string raw = toLowerAscii(getString(section, key, ""));
        if (raw == "true" || raw == "1" || raw == "yes" || raw == "on") {
            return true;
        }
        if (raw == "false" || raw == "0" || raw == "no" || raw == "off") {
            return false;
        }
        return fallback;
    }

private:
    std::unordered_map<std::string, std::string> entries_;
};

} // namespace hma::hook
