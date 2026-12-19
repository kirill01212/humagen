#pragma once
#include "math.hpp"

namespace wlface {
// Read packed little-endian HM08 fields without unaligned pointer accesses.
struct Reader {
    const uint8_t *cursor;
    size_t left;
    template <class T> vector<T> read(size_t count) {
        if (count > left / sizeof(T)) throw std::invalid_argument("Incomplete HM08 block");
        vector<T> out(count);
        size_t n = count * sizeof(T);
        if (n) std::memcpy(out.data(), cursor, n);
        cursor += n;
        left -= n;
        return out;
    }
    int count() { return read<int>(1)[0]; }
};
struct Source {
    vector<uint16_t> quads, corners, lids, ids;
    vector<uint8_t> visibility, margin;
    vector<Vec> male, female;
    vector<uint16_t> uv;
    vector<int16_t> macro[8], feature[60], bases[4];
    vector<vector<int>> neighbours;
    vector<int> contours;
    int Lid(int side, int column, int row) const { return lids[((side > 0 ? 28 : 0) + column) * 11 + row]; }
    Source(Reader body, Reader extra) {
        const int n = body.count(), count = body.count(), texels = body.count();
        if (n != 13380 || count != 13378 || texels != 14517) throw std::invalid_argument("Expected HM08");
        quads = body.read<uint16_t>(4 * count);
        corners = body.read<uint16_t>(4 * count);
        uv = body.read<uint16_t>(2 * texels);
        for (int sex = 0; sex < 2; sex++) {
            (sex ? female : male) = body.read<Vec>(n);
            for (int i = 0; i < 4; i++)
                macro[4 * sex + i] = body.read<int16_t>(3 * n);
        }
        for (auto &v : feature)
            v = body.read<int16_t>(4 * body.count());
        lids = body.read<uint16_t>(2 * 28 * 11);
        visibility = body.read<uint8_t>(n);
        margin.resize(n);
        auto Occlude = [&](int first, int last, int mirror, int limit) {
            for (int k = first; k <= last; k++)
                for (int i : {k, k + mirror})
                    visibility[i] = std::min(visibility[i], uint8_t(limit));
        };
        Occlude(327, 332, 6762, 110);
        Occlude(345, 354, 6761, 63);
        Occlude(366, 366, 6760, 72);
        Occlude(381, 398, 6760, 38);
        Occlude(430, 438, 6760, 65);
        Occlude(443, 446, 6760, 55);
        Occlude(428, 429, 6760, 91);
        Occlude(475, 476, 6755, 93);
        Occlude(500, 503, 6749, 115);
        Occlude(3705, 3708, 6668, 58);
        Occlude(3731, 3734, 6668, 58);
        for (int side : {-1, 1})
            for (int j = 1; j < 28; j++)
                if (j != 14) {
                    margin[Lid(side, j, 2)] = j < 14 ? 126 : 46;
                    margin[Lid(side, j, 3)] = j < 14 ? 178 : 33;
                    margin[Lid(side, j, 4)] = j < 14 ? 85 : 15;
                    margin[Lid(side, j, 7)] = j < 14 ? 65 : 13;
                }
        ids = extra.read<uint16_t>(extra.count());
        for (auto &v : bases)
            v = extra.read<int16_t>(3 * ids.size());
        if (ids.size() != 4283 || body.left || extra.left) throw std::invalid_argument("Unexpected face data");
        neighbours.resize(n);
        for (int i = 0; i < 4 * count; i++) {
            int a = quads[i], b = quads[(i & ~3) + ((i + 1) & 3)];
            if (male[a].y >= 6.8f) neighbours[a].push_back(b);
        }
        for (int i = 0; i < n; i++)
            if (neighbours[i].size() >= 3) contours.push_back(i);
    }
};
} // namespace wlface
