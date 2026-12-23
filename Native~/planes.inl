// Bend the lip contact in cross-section. The upper and lower returns
// overlap in projection but remain separated at each depth. Use common
// depths for both walls: opposing HM08 columns have unequal spacing.
inline void Human::RollLips(float bow) {
    float mid = .5f * (p[468].y + p[494].y);
    float front = Min(p[468].z, p[494].z) - .00063f;
    for (int side : {-1, 1}) {
        auto column = [side](int j) { return side < 0 ? j : (38 - j) % 38; };
        auto tip = p[Mouth[1][column(12)]];
        for (int j = 0; j <= 19; ++j) {
            if (side > 0 && (j == 0 || j == 19)) continue;
            float sign = j == 11 ? .42f : j == 12 ? -.42f : j < 11 ? 1.f : -1.f;
            for (int r = 1; r <= 4; ++r) {
                auto &q = p[Mouth[r][column(j)]];
                float x = std::abs(q.x);
                float t = x / std::abs(tip.x);
                float z = Lerp(front, tip.z - .00080f, Min(t * t, 1.f));
                float centre = LipArc(mid, tip.y, t, bow);
                float gap = std::array{.00119f, .00045f, .00036f, .00068f}[r - 1];
                float roll = std::array{-.00045f, -.00080f, .00036f, .00111f}[r - 1];
                float target = centre + roll + sign * gap;
                if (r == 1) {
                    q.y = Lerp(q.y, target, .52f);
                    q.z = Max(q.z, z + .00042f);
                } else {
                    q.y = target;
                    q.z = z - (r - 2) * .00115f;
                }
            }
            // Keep the lining behind the last bend at the commissure too.
            auto &back = p[Mouth[5][column(j)]];
            back.z = Min(back.z, p[Mouth[4][column(j)]].z - .00045f);
        }
    }
}
