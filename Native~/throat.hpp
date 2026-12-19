#pragma once
#include "source.hpp"
namespace wlface {
constexpr int Border[] = {757,  759,  760,  822,  1503, 1501, 1500, 1499,  1498, 846,  852,  1045, 1017,
                          858,  7709, 7737, 7563, 7557, 8182, 8183, 8184,  8185, 8187, 7533, 7479, 7478,
                          7476, 7491, 7489, 7488, 7496, 7631, 7630, 10359, 7512, 7509, 7526, 7510, 7508,
                          797,  793,  795,  814,  794,  798,  3691, 928,   929,  777,  769,  770,  772};
// Preserve the registration order for the Dirichlet problem between
// the 52-node boundary and the fixed mandibular crest.
struct Throat {
    static constexpr int crest[] = {
        780,  744,  746,  913,  920,  743,  3696, 742,  741,  740,  1001,  761,  762,  745,  749,  750,  817,
        823,  829,  835,  841,  842,  848,  1053, 1019, 854,  7711, 7745,  7559, 7553, 7552, 7546, 7540, 7534,
        7528, 7469, 7468, 7465, 7481, 7480, 7695, 7460, 7461, 7462, 10364, 7463, 7622, 7615, 7466, 7464};

    vector<int> points;
    vector<vector<int>> neighbours;
    vector<float> coordinate;
    vector<bool> boundary;
    vector<int> panels;
    Throat(const Source &data) : neighbours(data.male.size()), coordinate(data.male.size()), boundary(data.male.size()) {
        const auto &q = data.quads;
        for (int i = 0; i < (int)q.size(); i += 4) {
            if (data.male[q[i]].y + data.male[q[i + 1]].y + data.male[q[i + 2]].y + data.male[q[i + 3]].y <
                27.20f)
                continue;
            panels.push_back(i);
            for (int j = 0; j < 4; j++)
                neighbours[q[i + j]].push_back(q[i + (j + 1) % 4]);
        }
        vector<int> queue(std::begin(Border), std::end(Border));
        vector<bool> seen(data.male.size());
        for (int i : crest) {
            seen[i] = true;
            coordinate[i] = 1;
        }
        for (int i : queue)
            seen[i] = boundary[i] = true;
        for (size_t j = 0; j < queue.size(); j++)
            for (int k : neighbours[queue[j]])
                if (!seen[k]) {
                    queue.push_back(k);
                    seen[k] = true;
                }
        points.assign(queue.begin() + 52, queue.end());
        for (int i : data.ids) if (!seen[i]) coordinate[i] = 1;
        for (int pass = 0; pass < 50; pass++)
            for (int i : points) {
                float total = 0;
                for (int k : neighbours[i])
                    total += coordinate[k];
                coordinate[i] = total / neighbours[i].size();
            }
    }
};
} // namespace wlface
