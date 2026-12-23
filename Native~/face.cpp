// AtelierFace native face builder. Unity owns every uploaded mesh and material.
// Immutable HM08 data is shared. A build owns all deformed vertices and is
// released synchronously after the last blend-shape frame is submitted.
#include "mesh.hpp"
#include <memory>

namespace wlface {
struct Library {
    Source data;
    Throat throat;
    Library(Reader body, Reader extra) : data(body, extra), throat(data) {}
};
static std::unique_ptr<const Library> library;
struct Sizes {
    int count, indices, skinCount, skinIndices;
};
template <class T> void store(T *dest, const vector<T> &v) {
    if (dest) std::memcpy(dest, v.data(), v.size() * sizeof(T));
}
#if defined(_WIN32)
#define API extern "C" __declspec(dllexport)
#else
#define API extern "C" __attribute__((visibility("default")))
#endif
#if defined(__linux__) && defined(__x86_64__)
__asm__(".symver atan2f,atan2f@GLIBC_2.2.5");
#endif
API int WLF_Load(const uint8_t *body, int length, const uint8_t *extra, int size, int stride, int neck,
                 int head) {
    if (stride != sizeof(FaceSpec) || neck != int(J::Neck) || head != int(J::Head)) return 0;
    try {
        library = std::make_unique<Library>(Reader{body, size_t(length)}, Reader{extra, size_t(size)});
        return 1;
    } catch (...) {
        return 0;
    }
}
API Tailor *WLF_Sculpt(const FaceSpec *f, int groomed, int hat) {
    if (!library || f->version != 1) return nullptr;
    try {
        return new Tailor(library->data, library->throat, *f, groomed, hat);
    } catch (...) {
        return nullptr;
    }
}
API int WLF_Join(Tailor *m, const Vec *neck, const Binding *binding, const Vec *normals, int count,
                 float registration) {
    if (count != std::size(Border)) return 0;
    try {
        m->CutFace(neck, binding, normals, registration);
        return 1;
    } catch (...) {
        return 0;
    }
}
API int WLF_Eyes(Tailor *m) {
    try {
        m->Eyes();
        return 1;
    } catch (...) {
        return 0;
    }
}
API int WLF_Groom(Tailor *m, Sizes *sizes) {
    try {
        m->BuildLocks();
        m->FitLocks();
        m->GroomCoordinates();
        int n = int(m->vertices.size());
        if (m->detail.size() != size_t(n) || m->anatomy.size() != size_t(n) || m->weights.size() != size_t(n) ||
            m->colors.size() != size_t(n) || m->sources.size() != size_t(m->skinCount))
            return 0;
        *sizes = {n, int(m->triangles.size()), m->skinCount, m->skinIndices};
        return 1;
    } catch (...) {
        return 0;
    }
}
// Mesh.SetVertexBufferData consumes this exact stream, including the
// bind position repeated in TEXCOORD0 for wetness and dermal shading.
struct Vertex {
    Vec point, normal;
    Pixel color;
    Vec rest;
    Attr detail, anatomy;
    Vec coarse;
};
static_assert(sizeof(Vertex) == 84);
API void WLF_Copy(const Tailor *m, Vertex *v, int *indices, Binding *weights, Vec *rest, Vec *before,
                  int *sources, int *map, Vec *centres, float *depth) {
    for (size_t i = 0; i < m->vertices.size(); ++i)
        v[i] = {m->vertices[i], m->normals[i], m->colors[i], m->vertices[i],
                m->detail[i],   m->anatomy[i], m->shape[i]};
    // Skin and eyes repeat the bind position. A fine strand stores the
    // signed half width of its ribbon instead (see Tailor::strands).
    for (auto [i, half] : m->strands) {
        v[i].rest = half * -1.f;
        v[i + 1].rest = half;
    }
    store(indices, m->triangles);
    store(weights, m->weights);
    store(rest, m->human.p);
    store(before, m->before);
    store(sources, m->sources);
    store(map, m->map);
    std::memcpy(centres, m->centres, sizeof(m->centres));
    std::memcpy(depth, m->depth, sizeof(m->depth));
}
API int WLF_Normals(Tailor *m) {
    try {
        const auto &indices = m->triangles;
        auto &v = m->vertices;
        auto &n = m->normals;
        n.resize(v.size());
        for (int i = m->skinIndices; i < int(indices.size()); i += 3) {
            int a = indices[i], b = indices[i + 1], c = indices[i + 2];
            auto t = Cross(v[b] - v[a], v[c] - v[a]);
            n[a] += t;
            n[b] += t;
            n[c] += t;
        }
        for (int i = m->skinCount; i < int(n.size()); i++)
            n[i] = n[i] / Max(1.e-16f, n[i].length());
        for (int i = 0; i < m->skinCount; i++)
            n[i] = m->smooth[m->sources[i]];
        return 1;
    } catch (...) {
        return 0;
    }
}
// Orthographic skin chart for diffusion and self-occlusion. One texel
// stores the smooth outward normal and the frontmost depth in mm, in
// the skull frame. No camera, lights, hair or eye caps are baked in.
API int WLF_Dermis(const Tailor *m, Attr *chart, int size) {
    if (!chart || size < 2 || size > 2048 || m->normals.size() < m->skinCount) return 0;
    std::fill_n(chart, size * size, Attr{});
    float scale = size / .192f;
    auto Project = [&](int i) {
        const auto &v = m->vertices[i];
        return Vec((v.x + .096f) * scale - .5f, (v.y - 1.54f) * scale - .5f, v.z * 1000);
    };
    for (int k = 0; k < m->skinIndices; k += 3) {
        int ia = m->triangles[k], ib = m->triangles[k + 1], ic = m->triangles[k + 2];
        Vec a = Project(ia), b = Project(ib), c = Project(ic);
        Vec lo = Min(a, Min(b, c)), hi = Max(a, Max(b, c));
        if (hi.z <= 0) continue;
        b -= a;
        c -= a;
        float det = b.x * c.y - c.x * b.y;
        if (std::abs(det) < 1e-8f) continue;
        int x0 = std::max(0, int(std::ceil(lo.x))), x1 = std::min(size - 1, int(std::floor(hi.x)));
        int y0 = std::max(0, int(std::ceil(lo.y))), y1 = std::min(size - 1, int(std::floor(hi.y)));
        for (int y = y0; y <= y1; ++y)
            for (int x = x0; x <= x1; ++x) {
                float u = ((x - a.x) * c.y - (y - a.y) * c.x) / det;
                float v = ((y - a.y) * b.x - (x - a.x) * b.y) / det;
                if (u < 0 || v < 0 || u + v > 1) continue;
                float depth = a.z + u * b.z + v * c.z;
                auto &texel = chart[y * size + x];
                if (depth <= texel.w) continue;
                auto n = (m->normals[ia] * (1 - u - v) + m->normals[ib] * u + m->normals[ic] * v).unit();
                texel = {n.x, n.y, n.z, depth};
            }
    }
    return 1;
}
API void WLF_Pose(Tailor *m, int half, Vec *delta, Vec *dn) {
    const auto &v = m->vertices;
    const auto &ix = m->triangles;
    std::fill_n(delta, v.size(), Vec{});
    std::fill_n(dn, v.size(), Vec{});
    for (auto &motion : m->lidMotion)
        delta[motion.vertex] = half ? motion.close * .5f + motion.curve : motion.close;
    // Only the skin, lashes and eyes move. Accumulate on the main vertex
    // order and return zero normal deltas for every stationary node.
    for (size_t i = 0; i < ix.size(); i += 3) {
        int a = ix[i], b = ix[i + 1], c = ix[i + 2];
        if (m->detail[a].z >= 8) break;
        Vec origin = v[a] + delta[a];
        Vec n = Cross(v[b] + delta[b] - origin, v[c] + delta[c] - origin);
        dn[a] += n;
        dn[b] += n;
        dn[c] += n;
    }
    for (auto &motion : m->lidMotion) {
        int k = motion.vertex;
        Vec n = dn[k];
        m->shape[k] = n.length2() > 1.e-22f ? n / n.length() - m->normals[k] : Vec{};
    }
    std::fill_n(dn, v.size(), Vec{});
    for (auto &motion : m->lidMotion)
        dn[motion.vertex] = m->shape[motion.vertex];
}
API void WLF_Free(Tailor *m) {
    delete m;
}
} // namespace wlface
