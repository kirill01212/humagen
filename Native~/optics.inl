// The cap must extend behind the socket wall, but the tear film and
// penumbra follow the exposed margins (row 3). The two loops differ
// by several millimetres at the corners. Intersect them at the same X.
constexpr int rows = 21, cols = 41;
int start = vertices.size();
anatomy.resize(start);
auto Margin = [&](float x, bool upper) {
    auto a = Lid(side, upper, 0);
    for (int j = 1; j <= 14; ++j) {
        auto b = Lid(side, upper, j / 14.f);
        if (side * (x - b.x) <= 0) return Lerp(a, b, InverseLerp(a.x, b.x, x));
        a = b;
    }
    return a;
};
for (int lens = 0; lens < 2; lens++) {
    int first = vertices.size();
    for (int y = 0; y < rows; y++)
        for (int x = 0; x < cols; x++) {
            float u = (1.f + 12.f * x / (cols - 1)) / 14.f, t = y / float(rows - 1);
            Vec lo = Lid(side, false, u, 0), hi = Lid(side, true, u, 0);
            Vec q = Lerp(lo, hi, t);
            q.y += (2 * t - 1) * (.00048f + .0013f * std::sin(u * PI));
            Vec bottom = Margin(q.x, false), top = Margin(q.x, true);
            float gap = Max(.0001f, top.y - bottom.y);
            float below = q.y - bottom.y;
            Vec chart = (q - centre) / radius;
            float r2 = chart.x * chart.x + chart.y * chart.y;
            float clear = Smooth(1.88f, .41f, r2);
            float dome = Smooth(.04f, .45f, t) * Smooth(.96f, .55f, t) * clear;
            // Keep the optical layers behind the moving free edges.
            // The limbus blends back into the broader scleral sphere.
            float rim = Lerp(bottom.z, top.z, below / gap) - .00046f;
            float sphere = centre.z - .00121f * r2;
            q.z = Lerp(q.z - .00202f, Min(rim, sphere) - .00185f, dome);
            if (lens) q.z += .00013f + .00172f * dome;
            vertices.push_back(q);
            colors.push_back(Dye(face.irisRGB, .61f));
            weights.push_back(Pair(J::Head, J::Head, 0));
            detail.push_back({chart.x, chart.y, lens ? 6.2f : 6.f, (q.z - centre.z) / radius});
            anatomy.push_back({float(side), gap * 1000, u, below * 1000});
            if (x == 0 || y == 0) continue;
            int k = first + y * cols + x;
            triangles.insert(triangles.end(), {k - cols - 1, k - 1, k - cols, k - cols, k - 1, k});
        }
}
int apex = start + rows * cols / 2;
depth[side < 0 ? 0 : 1] = vertices[apex + rows * cols].z - vertices[apex].z;
