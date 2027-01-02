namespace Blurred;

static class Shaders
{
    const string Noise = """
        float hash(vec3 p) { p = fract(p * 0.3183 + 0.1); p *= 17.0; return fract(p.x * p.y * p.z * (p.x + p.y + p.z)); }
        float noise(vec3 x) { vec3 i = floor(x), f = fract(x); f = f * f * (3 - 2 * f);
            return mix(mix(mix(hash(i), hash(i + vec3(1,0,0)), f.x), mix(hash(i + vec3(0,1,0)), hash(i + vec3(1,1,0)), f.x), f.y),
                       mix(mix(hash(i + vec3(0,0,1)), hash(i + vec3(1,0,1)), f.x), mix(hash(i + vec3(0,1,1)), hash(i + vec3(1,1,1)), f.x), f.y), f.z); }
        float fbm(vec3 p) { return noise(p) * 0.55 + noise(p * 2.1) * 0.3 + noise(p * 4.3) * 0.15; }
        """;
    public const string MeshVs = """
        #version 330
        in vec3 vertexPosition; in vec3 vertexNormal; in vec4 vertexColor;
        uniform mat4 mvp; uniform mat4 matModel; uniform mat4 matNormal; uniform float time;
        out vec3 pos; out vec3 nor; out vec3 lp; out vec3 ln; out vec4 col;
        void main() { vec3 vp = vertexPosition; float who = vertexColor.a * 255.0 - 132.0; if (who > -0.5 && who < 7.5) vp.y += max(0.0, sin(time * (6.0 + who * 0.27) + who * 2.3)) * 0.20 * smoothstep(-0.1, 0.5, sin(time * 0.8 + who * 1.9)); float card = vertexColor.a * 255.0 - 142.0; if (card > -0.5 && card < 7.5) { float ph = card * 0.9 + vertexColor.b * 40.0, hop = max(0.0, sin(time * (5.0 + card * 0.35) + ph)) * smoothstep(-0.2, 0.6, sin(time * 0.7 + ph)); vec3 rt = normalize(vec3(vertexNormal.z, 0.0, -vertexNormal.x)); float sway = sin(time * (2.6 + card * 0.22) + ph) * 0.24 * (0.55 + 0.45 * hop); rt *= sign(dot(rt, vec3(0.731, 0.0, 0.682))); vp += rt * sway * vertexColor.g; vp.y += hop * 0.24; } lp = vp; ln = vertexNormal; pos = vec3(matModel * vec4(vp, 1)); nor = mat3(matNormal) * vertexNormal; col = vertexColor; gl_Position = mvp * vec4(vp, 1); }
        """;
    // One sky for the background, the fog and every reflection. mode 9 is the menu's photo studio.
    const string SkyFn = """
        uniform int theme; uniform vec3 accent;
        #define SUN (theme == 4 ? vec3(0.548, 0.407, -0.731) : theme == 0 ? vec3(0.700, 0.380, 0.605) : theme == 1 ? vec3(0.660, 0.330, -0.675) : vec3(0.532, 0.660, 0.372))
        vec3 horizon() { return theme == 4 ? vec3(0.660, 0.415, 0.300) : theme == 1 ? vec3(0.50, 0.60, 0.78) : theme == 2 ? vec3(0.78, 0.88, 0.96) : theme == 3 ? vec3(0.24, 0.10, 0.34) : theme == 9 ? accent * 0.5 : vec3(0.84, 0.50, 0.40); }
        vec3 zenith() { return theme == 4 ? vec3(0.085, 0.125, 0.235) : theme == 1 ? vec3(0.06, 0.13, 0.30) : theme == 2 ? vec3(0.16, 0.44, 0.86) : theme == 3 ? vec3(0.02, 0.02, 0.09) : theme == 9 ? accent * 0.16 : vec3(0.15, 0.15, 0.34); }
        vec3 sunCol() { return theme == 4 ? vec3(0.800, 0.480, 0.340) : theme == 1 ? vec3(1.10, 0.84, 0.72) : theme == 2 ? vec3(1.1, 1.02, 0.88) : theme == 3 ? vec3(0.45, 0.40, 0.72) : theme == 9 ? vec3(1.0) : vec3(1.22, 0.86, 0.58); }
        vec3 ambient() { return theme == 4 ? vec3(0.355, 0.380, 0.500) : theme == 1 ? vec3(0.40, 0.49, 0.64) : theme == 2 ? vec3(0.56, 0.61, 0.68) : theme == 3 ? vec3(0.34, 0.31, 0.52) : theme == 9 ? vec3(0.42) : vec3(0.46, 0.38, 0.50); }
        uniform vec4 lamps[10];
        // Street lamps: warm pools of light on everything below them.
        vec3 lampLight(vec3 p, vec3 n) { vec3 s = vec3(0); for (int i = 0; i < 10; i++) { if (lamps[i].w <= 0.0) continue; vec3 d = lamps[i].xyz - p; float l2 = dot(d, d); if (l2 > 620.0 || d.y < 0.0) continue; vec3 k = d / sqrt(l2); s += lamps[i].w * max(dot(n, k) * 0.85 + 0.15, 0.0) * smoothstep(0.30, 0.88, k.y) * 150.0 / (l2 + 30.0) * smoothstep(620.0, 250.0, l2); } return s * vec3(2.20, 1.29, 0.63); }
        // Short-lived lights: explosions, nitro and rockets. And the headlights of the nearest cars.
        uniform vec4 fires[4]; uniform vec3 fireCol[4]; uniform vec4 beams[3]; uniform vec3 beamDir[3];
        vec3 dynLight(vec3 p, vec3 n) { vec3 s = vec3(0);
            for (int i = 0; i < 4; i++) { if (fires[i].w <= 0.0) continue; vec3 d = fires[i].xyz - p; float l2 = dot(d, d); s += fireCol[i] * fires[i].w * max(dot(n, d / sqrt(l2 + 0.01)) * 0.75 + 0.25, 0.0) / (1.0 + l2 * 0.10) * smoothstep(1400.0, 200.0, l2); }
            for (int i = 0; i < 3; i++) { if (beams[i].w <= 0.0) continue; vec3 d = p - beams[i].xyz; float z = dot(d, beamDir[i]); if (z < 0.3 || z > 62.0) continue; float a = length(d - beamDir[i] * z) / (z + 1.5); s += vec3(1.0, 0.90, 0.74) * beams[i].w * smoothstep(0.46, 0.04, a) * (max(dot(n, -normalize(d)), 0.0) * 0.8 + 0.28) * smoothstep(62.0, 6.0, z) * smoothstep(0.3, 4.0, z); } return s; }
        uniform vec3 accent2;
        // Evening haze in the city: everything fades with distance, tall towers stand out of it a little.
        float haze(float dist, float y, float fog) { if (theme < 2) return (1.0 - exp(-pow(dist / (430.0 * fog), 1.5))) * mix(1.0, 0.80, smoothstep(10.0, 90.0, y)); if (theme != 4) return smoothstep(110.0 * fog, 520.0 * fog, dist); return (1.0 - exp(-pow(dist / (330.0 * fog), 1.35))) * mix(1.0, 0.72, smoothstep(15.0, 110.0, y)); }
        vec3 sky(vec3 d) {
            float y = max(d.y, 0.0); vec3 c = mix(horizon(), zenith(), pow(y, 0.55)); if (d.y < 0.0) c = mix(horizon(), horizon() * 0.35, min(1.0, -d.y * 5.0));
            if (theme == 9) { float a = smoothstep(0.17, 0.0, abs(d.y - 0.62 - d.x * 0.1)) + 0.9 * smoothstep(0.10, 0.0, abs(d.y - 0.27)) * step(0.0, d.z) + 0.8 * smoothstep(0.17, 0.0, abs(d.x + 0.55)) * step(0.1, d.y); vec3 w = a * vec3(1.45); /* white light tubes give the paint its sharp shine, two narrow coloured ones sit beside them */ float up = smoothstep(0.0, 0.06, d.y); w += (accent2 * smoothstep(0.10, 0.05, abs(d.x + 0.84)) + accent * smoothstep(0.10, 0.05, abs(d.x - 0.74))) * up * 1.5; return c * 0.8 + w; }
            float s = max(dot(d, SUN), 0.0); return c + sunCol() * (pow(s, 900.0) * (theme == 4 ? 2.6 : 4.0) + pow(s, 24.0) * (theme == 4 ? 0.18 : 0.22));
        }
        """;
    public const string Sky = "#version 330\n" + Noise + SkyFn + """
        in vec3 lp; out vec4 o; uniform float time; uniform float glowPass;
        void main() { vec3 d = normalize(lp), c = sky(d); if (glowPass > 0.5) { o = vec4(theme == 9 ? vec3(0) : sunCol() * pow(max(dot(d, SUN), 0.0), 700.0) * (theme == 4 ? 0.6 : 1.0), 1); return; }
            if (theme == 1 && d.y > 0.02) { vec2 q = d.xz / (d.y + 0.22); float w = fbm(vec3(q * 0.9, time * 0.05)), b = smoothstep(0.07, 0.0, abs(w - 0.47)) * smoothstep(0.02, 0.3, d.y); c += b * mix(vec3(0.15, 0.95, 0.65), vec3(0.45, 0.35, 1.0), smoothstep(0.1, 0.6, d.y)) * (0.35 + 0.4 * noise(vec3(q * 7.0, time * 0.3))); }
            if (theme == 4 && d.y > 0.0) { vec2 q = d.xz / (d.y + 0.20); float w = fbm(vec3(q * vec2(0.55, 1.5) + time * 0.004, 2.0)), k = smoothstep(0.46, 0.82, w) * smoothstep(0.02, 0.30, d.y); c = mix(c, mix(vec3(0.72, 0.400, 0.290), vec3(0.290, 0.220, 0.270), smoothstep(0.60, 0.85, w)), k * 0.60); }
            if (theme == 2 || theme == 0) { vec2 q = d.xz / (d.y + 0.14); float k = smoothstep(0.5, 0.78, fbm(vec3(q * 0.75 + time * 0.006, 2.0))) * smoothstep(0.02, 0.25, d.y); c = mix(c, horizon() * 0.45 + sunCol() * 0.55, k * 0.6); }
            if (theme == 3) { vec3 g = floor(d * 190.0); c += step(0.9975, hash(g)) * smoothstep(0.05, 0.4, d.y) * 0.8; } o = vec4(c, 1); }
        """;
    // Soft sun shadows from one depth map that follows the player.
    const string ShadowFn = """
        uniform sampler2D shadowMap; uniform mat4 lightVP; uniform float texel; uniform float coarse;
        float shade(vec3 p, vec3 n) {
            vec4 q = lightVP * vec4(p + n * max(texel * 3.0, 0.05), 1); vec3 c = q.xyz / q.w * 0.5 + 0.5; vec2 e = abs(c.xy - 0.5); float edge = smoothstep(0.5, 0.42, max(e.x, e.y)); if (edge <= 0.0 || c.z > 1.0) return 1.0;
            // every texel counts by how much of it lies under the soft brush, so edges blur evenly instead of in steps
            float bias = theme == 4 || theme < 2 ? 0.00035 : 0.0006; if (coarse > 0.5) return c.z - bias > texture(shadowMap, c.xy).r ? 1.0 - edge : 1.0; vec2 g = c.xy * vec2(textureSize(shadowMap, 0)) - 0.5, b = floor(g), f = g - b; float s = 0.0; for (int x = -2; x <= 3; x++) for (int y = -2; y <= 3; y++) { float w = (x == -2 ? 1.0 - f.x : x == 3 ? f.x : 1.0) * (y == -2 ? 1.0 - f.y : y == 3 ? f.y : 1.0); s += c.z - bias > texelFetch(shadowMap, ivec2(b) + ivec2(x, y), 0).r ? 0.0 : w; } s /= 25.0; return mix(1.0, s * s * (3.0 - 2.0 * s), edge);
        }
        """;
    // World surfaces: clean flat colour, soft light, clear reflections, no grain. The material is stored in vertex alpha: road 240, ground 200, wall 210, building 220, ice 190, light 150, metal 160, plain 255.
    public const string Solid = "#version 330\n" + Noise + SkyFn + ShadowFn + """
        in vec3 pos; in vec3 nor; in vec3 lp; in vec3 ln; in vec4 col; out vec4 o;
        uniform vec4 colDiffuse; uniform vec3 eye; uniform float emit; uniform float glowPass; uniform float probe; uniform samplerCube env; uniform float time; uniform sampler2D mirrorMap; uniform vec4 plane; uniform vec2 screen; uniform float planar; uniform float clip; uniform float fog; uniform float cover; uniform sampler2D signs; uniform sampler2D behind; uniform sampler2D behindDep; uniform float through; uniform vec3 camR; uniform vec3 camU;
        // Glitter in sand and snow: every grain is a tiny mirror with its own tilt and lights up when it happens to face the sun. The grains grow with distance so that they never get smaller than a pixel.
        float glint(vec3 p, vec3 n, vec3 v, float dist) {
            float px = sqrt(length(dFdx(p)) * length(dFdy(p))), k = max(0.0, log2(px * 1.25 / 0.018)), s = 0.0; vec3 h1 = normalize(v + SUN), h2 = normalize(v + vec3(-0.35, 0.85, 0.25));
            for (int j = 0; j < 2; j++) { float lv = floor(k) + float(j), cell = 0.018 * exp2(lv), w = j == 0 ? 1.0 - fract(k) : fract(k); vec2 q = p.xz / cell, id = mod(floor(q), 811.0), f = fract(q) - 0.5; vec3 r = vec3(hash(vec3(id, 1.0 + lv)), hash(vec3(id, 5.0 + lv)), hash(vec3(id, 9.0 + lv))), g = normalize(n + (r - 0.5) * 1.5); s += w * (smoothstep(0.982, 0.997, dot(g, h1)) * 1.6 + 0.8 * smoothstep(0.990, 0.999, dot(g, h2))) * smoothstep(0.42, 0.12, length(f - (r.xy - 0.5) * 0.3)); }
            return s * (1.0 - 0.9 * smoothstep(12.0, 80.0, dist)) * (1.0 - smoothstep(80.0, 130.0, dist)); }
        // Inside of ice: white cracks and small bubbles at several depths. They shift against each other as the view moves.
        float veins(vec3 p, vec3 rd, float dist) { float s = 0.0, t = 0.05; for (int i = 0; i < 5; i++) { float fi = float(i); vec3 q = p + rd * t, dir = normalize(vec3(sin(fi * 2.4 + 0.6), 0.35 * cos(fi * 1.7), cos(fi * 2.4 + 0.6))); float a = dot(q, dir) * 0.17 + 0.30 * noise(q * 0.22 + fi * 5.0) + 0.030 * noise(q * 1.6), l = abs(fract(a + fi * 0.37) - 0.5) / 0.17, w = 0.018 + 0.0022 * dist, on = smoothstep(0.42, 0.62, noise(q * 0.20 + fi * 11.0)); s += on * (smoothstep(w, 0.0, l) * 0.75 * min(1.0, 0.06 / w) + 0.16 * smoothstep(0.9, 0.0, l) * noise(q * 2.2 + 3.0)) * exp(-t * 0.22); vec3 b = q * 2.6, id = floor(b); float r = hash(id); s += step(0.94, r) * smoothstep(0.24 * r, 0.05, length(fract(b) - 0.5)) * 0.35 * exp(-t * 0.5) * smoothstep(45.0, 15.0, dist); t = t * 2.1 + 0.15; } return min(s, 1.0); }
        float depthAt(vec2 u) { return 800.0 / (1600.25 - (texture(behindDep, u).r * 2.0 - 1.0) * 1599.75); }
        vec3 mirror(vec3 r, float rough) { if (probe > 0.5 || rough < 0.0) return sky(r); if (rough < 0.005) return texture(env, r).rgb; vec3 a = normalize(cross(r, vec3(0.3, 0.9, 0.2))) * rough, b = cross(r, a), c = texture(env, r).rgb; for (int i = 0; i < 8; i++) { float t = float(i) * 0.785; c += texture(env, r + (a * cos(t) + b * sin(t)) * (i % 2 == 0 ? 1.0 : 0.5)).rgb; } return c / 9.0; }
        // Prototype grid: crisp lines every 2 m, stronger ones every 10 m, fading out before they could flicker.
        float grid(vec2 p, float w) { vec2 f = fwidth(p) + 1e-5, d = abs(fract(p - 0.5) - 0.5), a = 1.0 - smoothstep(vec2(w), vec2(w) + f * 1.3, d); return max(a.x, a.y) * (1.0 - smoothstep(0.15, 0.5, max(f.x, f.y))); }
        float seg2(vec2 p, vec2 a, vec2 b) { vec2 q = p - a, d = b - a; return length(q - d * clamp(dot(q, d) / dot(d, d), 0.0, 1.0)); }
        float soft(float e, float x, float w) { return smoothstep(e - w, e + w, x); }
        // Looks through a window into a simple room: d is the view ray (x across, y up, z inwards). Returns light and depth.
        vec3 room(vec2 p, vec2 size, float deep, vec3 d, float id, vec3 wall) {
            vec3 k = vec3(((d.x > 0.0 ? size.x : 0.0) - p.x) / (abs(d.x) < 1e-3 ? (d.x > 0.0 ? 1e-3 : -1e-3) : d.x), ((d.y > 0.0 ? size.y : 0.0) - p.y) / (abs(d.y) < 1e-3 ? (d.y > 0.0 ? 1e-3 : -1e-3) : d.y), deep / max(d.z, 1e-3)); float t = min(k.x, min(k.y, k.z)); vec3 q = vec3(p, 0.0) + d * t; float lit = 1.0 - 0.45 * q.z / deep;
            if (t == k.y) return d.y > 0.0 ? mix(wall * 0.9, vec3(1.25, 1.18, 1.05), step(abs(fract(q.z * 0.5) - 0.5), 0.12)) * lit : wall * 0.45 * lit; return wall * (t == k.z ? 0.62 + 0.3 * hash(vec3(floor(q.x * 0.9), id, 1.0)) : 0.72) * lit; }
        void main() {
            float off = dot(pos, plane.xyz) + plane.w; if (clip > 0.5 && off < 0.04) discard; int m = int(col.a * 255.0 + 0.5); vec3 n = normalize(nor), c = colDiffuse.rgb * col.rgb, v = normalize(eye - pos); float dist = distance(eye, pos), pit = theme == 1 && fog < 1.5 ? smoothstep(18.0, 90.0, eye.y - pos.y) : 0.0, far = max(haze(dist, pos.y, fog), 0.86 * pit), e = max(emit, m == 150 ? 0.75 : 0), gloss = 0.04, rough = 0.06, glow = 0, top = 0.25;
            float wet = 0.5, spill = 0.0; bool road = m == 240 || m == 241; if (road) { gloss = theme == 4 ? 0.10 : 0.13; rough = 0.04; top = theme == 4 ? 0.85 : 0.95; } else if (m == 200) { gloss = theme == 1 ? 0.03 : 0.0; top = theme == 1 ? 0.25 : 0.06; rough = 0.1; } else if (m == 210) { gloss = 0.08; rough = 0.03; top = 0.5; }
            else if (m == 220) { gloss = 0.06; rough = 0.02; top = 0.6; c *= 0.82 + 0.18 * smoothstep(0.0, 14.0, pos.y); } else if (m == 190) { gloss = 0.28; rough = 0.0; top = 0.9; glow = n.y > 0.8 ? 0.0 : 0.06 + 0.22 * pow(1 - max(dot(n, v), 0), 2.0); } else if (m == 160) { gloss = 0.42; rough = 0.02; top = 0.9; } else if (m == 255) { gloss = 0.10; rough = 0.015; top = 0.7; }
            if (theme == 4 && m == 150) c *= 1.9; float seen = 1.0; if (m == 206 || m == 207) { // foliage: leaves are cut out of the cards, far away they melt into a soft bunch
                float bt = floor(col.b * 255.0 + 0.5), hue = floor(bt / 32.0), lit = mod(bt, 32.0) / 31.0, tint = 0.5; vec2 q = col.rg; seen = 0.0;
                if (m == 206) { for (int k = 0; k < 3; k++) { float fk = float(k), a = 0.5 + fk * 1.15, sc = 7.4 + fk * 1.3; vec2 p = mat2(cos(a), sin(a), -sin(a), cos(a)) * (q - 0.5) * sc, ce = floor(p), fr = p - ce - 0.5; float h1 = hash(vec3(ce, fk + hue)), h2 = hash(vec3(ce, fk + 9.0)), t = h1 * 6.2832, w = length(fwidth(p)) * 0.5 + 1e-4; vec2 l = mat2(cos(t), sin(t), -sin(t), cos(t)) * (fr - (vec2(h2, fract(h2 * 7.0)) - 0.5) * 0.22);
                        float d = abs(l.y) - 0.23 * (1.0 - l.x * l.x / 0.2025), leaf = smoothstep(w, -w, d) * step(length(ce + 0.5) / sc * 2.0 + h2 * 0.45, 1.05); leaf = mix(leaf, smoothstep(1.0, 0.45, length(q - 0.5) * 2.0) * 0.62, smoothstep(0.22, 0.6, w)); if (leaf > seen) { seen = leaf; tint = mix(h2, 0.5, smoothstep(0.1, 0.4, w)); } } }
                else { float sd = abs(q.y - 0.5) * 2.0, x = q.x * 24.0 - sd * 3.0, w = fwidth(x) + 1e-4, prof = min(1.0, 0.35 + q.x * 3.0) * sqrt(max(1.0 - q.x * q.x, 0.0)), k = abs(fract(x) - 0.5); tint = hash(vec3(floor(x), step(0.5, q.y), 3.0)); float blade = smoothstep(w, -w, k - 0.40 * (1.0 - sd * sd / max(prof * prof, 1e-3))); seen = max(mix(blade, 0.6 * step(sd, prof), smoothstep(0.3, 0.9, w)), step(sd, 0.05)); }
                if (seen < (cover > 0.5 ? 0.06 : 0.45)) discard; c = hue < 0.5 ? vec3(0.27, 0.34, 0.15) : hue < 1.5 ? vec3(0.33, 0.37, 0.16) : hue < 2.5 ? vec3(0.22, 0.31, 0.17) : hue < 3.5 ? vec3(0.29, 0.34, 0.16) : vec3(0.26, 0.35, 0.18); c *= (0.42 + 0.75 * lit) * (0.93 + 0.14 * tint); n = normalize(n + SUN * 0.30); }
            if (m >= 142 && m < 150) { // cardboard cutout: a flat printed figure with a white border, plain brown card behind
                vec2 q = vec2((col.r - 0.5) * 1.0, col.g * 2.0); float id = floor(col.b * 255.0 + 0.5), h1 = hash(vec3(id, 1.0, 1.0)), h2 = hash(vec3(id, 2.0, 1.0)), h3 = hash(vec3(id, 3.0, 1.0)), h4 = hash(vec3(id, 4.0, 1.0)), sx = abs(q.x), px = length(fwidth(q)) * 0.6 + 1e-4; int pose = int(h1 * 4.0);
                vec2 hand = pose == 0 ? vec2(0.33, 1.86) : pose == 1 ? (q.x > 0.0 ? vec2(0.30, 1.88) : vec2(0.30, 0.94)) : pose == 2 ? vec2(0.10, 1.16) : vec2(0.27, 0.92), elb = pose == 0 ? vec2(0.33, 1.56) : pose == 1 ? (q.x > 0.0 ? vec2(0.33, 1.56) : vec2(0.29, 1.16)) : pose == 2 ? vec2(0.30, 1.14) : vec2(0.28, 1.14); vec2 p = vec2(sx, q.y);
                float head = length((q - vec2(0.0, 1.63)) * vec2(1.25, 1.0)) - 0.125, hair = h2 > 0.5 ? length((q - vec2(0.0, 1.655)) * vec2(1.15, 1.0)) - 0.140 : max(length((p - vec2(0.0, 1.58)) * vec2(1.0, 0.72)) - 0.155, 1.34 - q.y), torso = max(abs(q.y - 1.13) - 0.31, sx - 0.185 - 0.05 * smoothstep(1.0, 1.42, q.y)) - 0.02, arm = min(seg2(p, vec2(0.195, 1.37), elb), seg2(p, elb, hand)) - 0.050, leg = seg2(p, vec2(0.085, 0.84), vec2(0.115 + 0.04 * h3, 0.10)) - 0.078, shoe = seg2(p, vec2(0.12, 0.06), vec2(0.18, 0.05)) - 0.050, palm = length(p - hand) - 0.058;
                float all1 = min(min(min(head, hair), min(torso, arm)), min(min(leg, shoe), palm)); if (all1 > 0.045) discard; int sh = int(h3 * 7.0); vec3 shirt = sh == 0 ? vec3(0.52, 0.09, 0.08) : sh == 1 ? vec3(0.08, 0.13, 0.26) : sh == 2 ? vec3(0.62, 0.60, 0.55) : sh == 3 ? vec3(0.06, 0.065, 0.075) : sh == 4 ? vec3(0.27, 0.29, 0.32) : sh == 5 ? vec3(0.58, 0.36, 0.10) : vec3(0.13, 0.25, 0.20), pants = mix(vec3(0.07, 0.10, 0.19), vec3(0.20, 0.17, 0.13), step(0.6, h4)), skin = mix(vec3(0.72, 0.50, 0.37), vec3(0.28, 0.16, 0.10), h4 * h4), dark = mix(vec3(0.05, 0.035, 0.03), vec3(0.42, 0.28, 0.12), step(0.7, h2));
                c = vec3(0.80); c = mix(c, dark, soft(0.0, -hair, px)); c = mix(c, pants, soft(0.0, -leg, px)); c = mix(c, vec3(0.05), soft(0.0, -shoe, px)); c = mix(c, shirt, soft(0.0, -torso, px)); c = mix(c, vec3(0.80), soft(0.0, -torso, px) * soft(0.045, 0.09 - abs(q.y - 1.20), px) * step(0.55, h2)); c = mix(c, shirt * 0.80, soft(0.0, -arm, px)); c = mix(c, skin, soft(0.0, -palm, px)); float face = soft(0.0, -head, px) * step(q.y, 1.70 + 0.03 * h1); c = mix(c, skin, face);
                c = mix(c, vec3(0.03), face * max(soft(0.0, 0.014 - length(p - vec2(0.042, 1.645)), px), soft(0.0, 0.012 - abs(length(q - vec2(0.0, 1.60)) - 0.040), px) * step(q.y, 1.585))); /* a printed smile */ c *= 0.58; }
            float dull = 0.0; if (m == 206 || m == 207) { gloss = 0.0; top = 0.0; } if (m == 130 || m >= 132 && m < 140) { gloss = 0.03; top = 0.06; rough = 0.25; dull = 0.10; }
            if (m == 131) { // galvanised guard rail: cool bare zinc that mirrors the surroundings, a little dirt in the folds
                float z1 = noise(pos * 5.0), z2 = fbm(pos * vec3(0.9, 3.0, 0.9)); c = vec3(0.40, 0.42, 0.45) * (0.86 + 0.16 * z1) * mix(0.72, 1.06, smoothstep(0.25, 0.65, z2)); gloss = 0.34; top = 0.75; rough = 0.10; dull = 0.10; }
            if (m == 140) { // raw sheet steel: uneven mill scale, a few long scratches, slightly beaten, rusting in from the edges
                vec2 q = abs(ln.y) > 0.6 ? lp.xz : abs(ln.x) > 0.6 ? lp.zy : lp.xy; float sd = col.g * 41.0, e1 = col.b, b1 = fbm(vec3(q * 2.8, sd)), b2 = noise(vec3(q * 11.0, sd + 5.0)), fw = fwidth(q.x) + fwidth(q.y);
                c = mix(vec3(0.40, 0.415, 0.44), vec3(0.54, 0.55, 0.565), smoothstep(0.30, 0.68, b1)) * (0.90 + 0.25 * hash(vec3(sd, 1.0, 2.0))); c += (noise(vec3(q.x * 1.5, q.y * 24.0, sd)) - 0.5) * 0.07 * (1.0 - smoothstep(0.01, 0.03, fw));
                for (int i = 0; i < 4; i++) { float a = hash(vec3(sd, float(i), 3.0)) * 1.2 - 0.6, k = dot(q, vec2(sin(a), cos(a))) - hash(vec3(float(i), sd, 7.0)) * 1.2; c += 0.16 * (1.0 - smoothstep(0.002, 0.002 + fw, abs(fract(k) - 0.5))) * smoothstep(0.45, 0.6, noise(vec3(q * 3.0, float(i) + sd))); }
                float rust = smoothstep(0.80, 1.02, e1 * e1 * e1 * 0.50 + b1 * 0.42 + b2 * 0.22); c = mix(c, mix(vec3(0.20, 0.085, 0.04), vec3(0.40, 0.19, 0.08), b2), rust * 0.9); c += 0.14 * smoothstep(0.96, 1.0, e1) * (1.0 - rust);
                n = normalize(n + (vec3(noise(lp * 3.6 + sd), noise(lp * 3.6 + sd + 9.0), noise(lp * 3.6 + sd + 17.0)) - 0.5) * 0.11); c *= colDiffuse.rgb; gloss = 0.17 * (1.0 - rust); top = 0.10; rough = 0.24; dull = 0.22 * (1.0 - rust); }
            if (m == 170) { c = vec3(0.012, 0.011, 0.014) + 0.05 * (0.5 + 0.5 * cos(6.2832 * (fbm(vec3(pos.xz * 0.55, pos.y * 0.5)) * 2.6 + vec3(0.0, 0.33, 0.67)))) * smoothstep(0.35, 0.7, fbm(pos * 0.8 + 4.0)); gloss = 0.22; top = 0.9; rough = 0.0; } // oil: black and glossy with a faint sheen
            vec3 add = vec3(0); float spark = 0.0; vec3 flat0 = n;
            if (m == 180) { // drivable wall: its grid follows the curve
                vec2 g = vec2(col.r, col.g * 28.33), f = fwidth(g) + 1e-5; float l0 = min(g.x, 1.0 - g.x) * 2.0, l1 = abs(fract(g.y * 0.5 - 0.5) - 0.5) * 2.0, a = 1.0 - smoothstep(0.025, 0.025 + f.x * 3.0, l0), b = 1.0 - smoothstep(0.025, 0.025 + f.y * 1.5, l1); a *= 1.0 - smoothstep(0.2, 0.6, f.x); b *= 1.0 - smoothstep(0.3, 1.0, f.y);
                c = mix(vec3(0.27, 0.49, 0.70), vec3(0.34, 0.60, 0.82), smoothstep(0.0, 14.0, g.y)) * colDiffuse.rgb; c = mix(c, vec3(0.88, 0.95, 1.0), max(a, b) * 0.16); gloss = 0.08; top = 0.35; rough = 0.05;
                if (theme == 1) { float ve = probe < 0.5 && dist < 200.0 ? veins(pos, refract(-v, n, 0.76), dist) : 0.1; c = mix(mix(vec3(0.08, 0.22, 0.30), vec3(0.24, 0.46, 0.56), smoothstep(0.0, 20.0, g.y)), vec3(0.74, 0.91, 0.98), ve * 0.7); c = mix(c, vec3(0.88, 0.96, 1.0), b * 0.09); gloss = 0.12; top = 0.92; rough = 0.02; }
                else if (theme == 0) { float w = fbm(pos * 0.06); c = mix(vec3(0.50, 0.25, 0.165), vec3(0.68, 0.39, 0.26), smoothstep(0.25, 0.75, noise(vec3(g.y * 0.5 + w * 3.0, 2.0, 1.0)))); c = mix(c, vec3(0.95, 0.78, 0.62), b * 0.10); gloss = 0.07; top = 0.45; rough = 0.05; } }
            if (m == 201) { // sand: wind ripples, a warm sheen against the light, glitter, and thin veils of sand blown along the ground
                vec2 q = pos.xz; float big = noise(vec3(q * 0.028, 2.0)), ph = dot(q, vec2(0.82, 0.57)) * 4.6 + noise(vec3(q * 0.16, 5.0)) * 9.0 + noise(vec3(q * 0.7, 7.0)) * 1.6, fw = fwidth(ph), near = 1.0 - smoothstep(0.5, 2.2, fw); n = normalize(n - vec3(0.82, 0.0, 0.57) * cos(ph + 0.6 * sin(ph)) * 0.17 * near * smoothstep(0.15, 0.6, big));
                c = mix(vec3(0.68, 0.43, 0.27), vec3(0.88, 0.62, 0.41), smoothstep(0.2, 0.8, fbm(vec3(q * 0.035, 1.0)))) * (1.0 + 0.05 * near * sin(ph)); float wind = noise(vec3(dot(q, vec2(0.82, 0.57)) * 0.05 - time * 0.9, dot(q, vec2(-0.57, 0.82)) * 0.45, time * 0.25)); c = mix(c, vec3(1.0, 0.72, 0.50), 0.22 * smoothstep(0.62, 0.90, wind) * smoothstep(120.0, 20.0, dist));
                spark = probe < 0.5 ? glint(pos, n, v, dist) : 0.0; add = sunCol() * pow(1.0 - max(dot(n, v), 0.0), 4.0) * 0.16 * max(dot(-v, SUN) * 0.5 + 0.6, 0.0); gloss = 0.015; top = 0.05; rough = 0.3; }
            if (m == 208) { // snow: soft and bluish in the shade, glittering. Where the wind has cleared a pond, clear ice with cracks down in the dark.
                vec2 q = pos.xz; n = normalize(n + vec3(noise(vec3(q * 0.55, 1.0)) - 0.5, 0.0, noise(vec3(q * 0.55, 9.0)) - 0.5) * 0.22 + vec3(noise(vec3(q * 3.1, 1.0)) - 0.5, 0.0, noise(vec3(q * 3.1, 9.0)) - 0.5) * 0.10 * smoothstep(60.0, 10.0, dist)); c = vec3(0.80, 0.855, 0.94); add = vec3(0.03, 0.06, 0.11) * (1.0 - max(dot(n, SUN), 0.0)); spark = probe < 0.5 ? glint(pos, n, v, dist) : 0.0; gloss = 0.02; top = 0.10; rough = 0.3;
                float bare = smoothstep(0.80, 0.64, flat0.y + 0.22 * (fbm(pos * 0.14) - 0.5)); if (bare > 0.01) { float st = noise(vec3((pos.y + fbm(pos * 0.045) * 9.0) * 0.34, 1.0, 1.0)); c = mix(c, mix(vec3(0.15, 0.175, 0.215), vec3(0.28, 0.31, 0.36), st), bare); add *= 1.0 - bare; spark *= 1.0 - bare; n = normalize(n + (vec3(noise(pos * 0.55), noise(pos * 0.55 + 9.0), noise(pos * 0.55 + 17.0)) - 0.5) * 0.4 * bare); } // too steep for snow
                float ice = smoothstep(0.42, 0.58, col.r + 0.45 * (fbm(vec3(q * 0.35, 3.0)) - 0.5)); if (ice > 0.01) { vec3 rd = refract(-v, flat0, 0.76); float ve = dist < 260.0 ? veins(pos, rd, dist) : 0.1; vec3 w1 = mix(vec3(0.035, 0.13, 0.20), vec3(0.09, 0.27, 0.36), noise(vec3(q * 0.05, 4.0))); c = mix(c, mix(w1, vec3(0.62, 0.84, 0.95), ve * 0.75), ice); n = normalize(mix(n, flat0, ice)); gloss = mix(gloss, 0.10, ice); top = mix(top, 0.95, ice); rough = mix(rough, 0.03, ice); add *= 1.0 - ice; spark *= 1.0 - ice; wet = 0.7; } }
            if (m == 212) { // rock. In the canyon layered sandstone with sand lying on it, elsewhere grey stone, with snow on everything flat where it is cold
                float w = fbm(pos * 0.045) * 9.0 + noise(pos * 0.5) * 0.7, y = pos.y + w, b1 = noise(vec3(y * 0.34, 1.0, 1.0)), b2 = noise(vec3(y * 1.35, 4.0, 2.0)); float lay = smoothstep(0.0, 0.16, abs(fract(y * 0.42) - 0.5)); n = normalize(n + (vec3(noise(pos * 0.55), noise(pos * 0.55 + 9.0), noise(pos * 0.55 + 17.0)) - 0.5) * 0.34); float flat1 = smoothstep(0.62, 0.86, flat0.y + 0.16 * (noise(pos * 0.9) - 0.5));
                if (theme == 0) { c = mix(vec3(0.44, 0.215, 0.145), vec3(0.70, 0.42, 0.285), b1); c = mix(c, vec3(0.83, 0.58, 0.42), smoothstep(0.66, 0.78, b2) * 0.55); c *= 0.86 + 0.14 * lay; c = mix(c, vec3(0.80, 0.54, 0.35), flat1 * 0.85); c *= 0.80 + 0.20 * smoothstep(-2.0, 12.0, pos.y); }
                else { c = mix(vec3(0.15, 0.175, 0.215), vec3(0.28, 0.31, 0.36), b1) * (0.9 + 0.1 * lay); if (theme == 1) { float sn = smoothstep(0.40, 0.62, flat0.y + 0.34 * (fbm(pos * 0.16) - 0.5) + 0.0016 * pos.y); c = mix(c, vec3(0.80, 0.855, 0.94), sn); n = normalize(mix(n, flat0, sn * 0.7)); add = vec3(0.03, 0.06, 0.11) * sn * (1.0 - max(dot(n, SUN), 0.0)); } } gloss = 0.03; top = 0.12; rough = 0.25; }
            if (m == 209) { // needles, with snow lying on them in the cold
                float k = noise(pos * vec3(9.0, 5.0, 9.0)), k2 = noise(pos * 2.3); c = mix(vec3(0.055, 0.115, 0.095), vec3(0.13, 0.23, 0.17), k); n = normalize(n + (vec3(k, noise(pos * 7.0 + 5.0), k2) - 0.5) * 0.7); if (theme == 1) c = mix(c, vec3(0.80, 0.86, 0.95), smoothstep(0.34, 0.62, flat0.y * 0.9 + 0.55 * (k2 - 0.5) + 0.25 * (k - 0.5) + 0.12 * col.r)); gloss = 0.01; top = 0.05; rough = 0.3; }
            if (m == 241 && theme < 2) { // open road: even asphalt with a clear mirror; sand or frost drifts in from the sides
                float x = abs(col.r * 2.0 - 1.0), lane = fract(col.r * 4.0), dr = smoothstep(0.50, 0.85, fbm(vec3(pos.xz * 0.11, 3.0)) * 0.9 + 0.55 * smoothstep(0.55, 1.0, x)); c = (theme == 0 ? vec3(0.175, 0.160, 0.170) : vec3(0.150, 0.175, 0.225)) * (0.95 + 0.10 * noise(vec3(pos.xz * 0.045, 9.0))); c *= 1.0 - 0.08 * (smoothstep(0.22, 0.0, abs(lane - 0.27)) + smoothstep(0.22, 0.0, abs(lane - 0.73)));
                gloss = 0.13; top = 0.95; rough = 0.04; wet = 0.5; c = mix(c, theme == 0 ? vec3(0.66, 0.40, 0.25) : vec3(0.66, 0.76, 0.88), dr * (theme == 0 ? 0.55 : 0.50)); gloss *= 1.0 - 0.6 * dr; top *= 1.0 - 0.55 * dr;
                if (col.b > 0.5) { float ve = probe < 0.5 && dist < 220.0 ? veins(pos, refract(-v, flat0, 0.76), dist) : 0.1; c = mix(mix(vec3(0.05, 0.20, 0.29), vec3(0.13, 0.36, 0.46), noise(vec3(pos.xz * 0.05, 4.0))), vec3(0.72, 0.91, 1.0), ve * 0.8); c = mix(c, vec3(0.80, 0.87, 0.95), 0.45 * smoothstep(0.62, 0.9, dr)); gloss = 0.16; top = 0.95; rough = 0.02; } } // bare ice
            else if (m == 241) { // city asphalt: smooth and even, a touch darker where the tyres run, and standing water
                float x = col.r * 2.0 - 1.0, lane = fract(col.r * 4.0); wet = smoothstep(0.34, 0.60, fbm(vec3(pos.xz * vec2(0.040, 0.040), 3.0)) + 0.10 * smoothstep(0.80, 0.97, abs(x))); c = vec3(0.155, 0.160, 0.178) * (0.96 + 0.08 * noise(vec3(pos.xz * 0.045, 9.0)));
                c *= 1.0 - 0.07 * (smoothstep(0.22, 0.0, abs(lane - 0.27)) + smoothstep(0.22, 0.0, abs(lane - 0.73)));
                c *= mix(1.0, 0.66, wet) * (1.0 - 0.25 * smoothstep(0.86, 1.0, abs(x))); gloss = mix(0.10, 0.20, wet); top = mix(0.85, 0.98, wet); rough = 0.03; }
            if (m == 202 || m == 203) { // pavement: big slabs along the road, light from the shop windows falling on it
                if (m == 203) spill = pow(clamp(1.0 - col.g, 0.0, 1.0), 1.6) * smoothstep(0.0, 0.22, col.r) * smoothstep(1.0, 0.78, col.r) * (0.55 + 0.9 * col.b); vec2 g = m == 203 ? vec2(0.5) : vec2(fract(col.r * 3.0), col.g), f = fwidth(vec2(col.r * 3.0, col.g)) + 1e-4, d = min(g, 1.0 - g); float l = max(1.0 - smoothstep(0.008, 0.008 + f.x, d.x), 1.0 - smoothstep(0.008, 0.008 + f.y, d.y)) * (1.0 - smoothstep(0.08, 0.3, max(f.x, f.y)));
                wet = smoothstep(0.46, 0.66, fbm(vec3(pos.xz * 0.11, 6.0))); c = vec3(0.40, 0.385, 0.37) * (0.94 + 0.10 * noise(vec3(pos.xz * 0.09, 2.0))); c *= mix(1.0, 0.72, wet); gloss = mix(0.09, 0.22, wet); top = mix(0.75, 0.96, wet); rough = 0.03; }
            if (m == 235) { c *= (0.96 + 0.08 * noise(pos * 0.06)) * (0.62 + 0.38 * smoothstep(0.0, 9.0, pos.y)); gloss = 0.085; top = 0.62; rough = 0.03; } // polished stone
            if (m == 230) { // building front. First the curtain walls of the towers, then stone and brick with real depth in the windows.
                int b3 = int(col.b * 255.0 + 0.5), kind = b3 / 16; float seed = float(b3 % 16), w = col.g * 63.75; bool glass = kind == 0 || kind == 1 || kind == 4; vec3 t = vec3(-n.z, 0.0, n.x); float sg = sign(dot(dFdx(pos), t) * dFdx(col.r) + dot(dFdy(pos), t) * dFdy(col.r)); vec3 ray = vec3(dot(-v, t) * sg, -v.y, max(dot(v, n), 0.05)); vec3 n0 = n;
                if (glass) {
                    float fh = 3.8, cols = max(1.0, floor(w / 2.6 + 0.5)), cw = w / cols; vec2 uv = vec2(col.r * cols, pos.y / fh), f = fwidth(uv) + 1e-5, id = floor(uv), q = fract(uv); float fade = 1.0 - smoothstep(0.30, 0.9, max(f.x, f.y)); vec3 pc = pos - t * sg * ((q.x - 0.5) * cw); vec3 gid = vec3(floor(pc.xz / 6.5), id.y + seed * 7.0), pid = vec3(floor(pc.xz * 1.3), id.y);
                    vec3 tint = kind == 0 ? vec3(0.085, 0.135, 0.170) : kind == 1 ? vec3(0.075, 0.120, 0.135) : vec3(0.055, 0.070, 0.095); float h1 = hash(gid), all1 = step(0.84, hash(vec3(id.y, seed, 5.0))), lit = max(step(0.85, h1), all1 * step(0.35, h1)), hp = hash(pid);
                    c = tint * (0.92 + 0.16 * hp); vec3 warm = mix(vec3(1.0, 0.74, 0.44), vec3(0.86, 0.92, 1.0), step(0.75, fract(h1 * 13.0))); float glassy = smoothstep(0.24 - f.y, 0.24 + f.y, q.y);
                    if (lit > 0.5) { vec3 in1 = fade > 0.02 && probe < 0.5 ? room(vec2(fract(col.r * cols / 2.0) * 2.0 * cw, q.y * fh), vec2(2.0 * cw, fh), 6.0, ray, h1, vec3(0.60, 0.55, 0.48)) : vec3(0.42); c = mix(c, mix(vec3(0.42), in1, fade) * warm * 1.15, glassy); e = 0.42 * glassy; }
                    c = mix(tint * 0.45, c, glassy); float bar = max(1.0 - smoothstep(0.030, 0.030 + f.x * 1.3, min(q.x, 1.0 - q.x)), 1.0 - smoothstep(0.016, 0.016 + f.y * 1.3, abs(q.y - 0.24))) * fade; c = mix(c, vec3(0.13, 0.135, 0.145), bar); e *= 1.0 - bar;
                    n = normalize(n + (t * (hp - 0.5) * 0.018 + vec3(0, (fract(hp * 17.0) - 0.5) * 0.014, 0)) * fade * (1.0 - bar)); /* no two panes hang quite the same */ gloss = mix(0.40, 0.10, bar) * mix(1.0, 0.45, lit); top = 0.95; rough = 0.012; }
                else {
                    int tone = int(mod(seed, 8.0)), wt = int(mod(floor(seed * 0.5) + float(kind), 4.0)); const float fh = 3.4; float bw = wt == 0 ? 3.3 : wt == 1 ? 4.1 : wt == 2 ? 4.9 : 2.9, cols = max(1.0, floor(w / bw + 0.5)), cw = w / cols; vec2 uv = vec2(col.r * cols, (pos.y + 1.9) / fh), f = fwidth(uv) + 1e-5, id = floor(uv), q = fract(uv); bool street = pos.y < 4.9;
                    float px = max(f.x * cw, f.y * fh) * 0.75, fade = 1.0 - smoothstep(0.30, 0.9, max(f.x, f.y)), close = 1.0 - smoothstep(0.02, 0.08, px), x = (q.x - 0.5) * cw, y = q.y * fh, sx = 1.0;
                    float hw = wt == 0 ? 0.86 : wt == 1 ? 1.22 : wt == 2 ? min(1.75, cw * 0.5 - 0.50) : 0.66, y0 = wt == 3 ? 0.42 : 0.62, y1 = 2.88; vec2 hb = vec2(hw, (y1 - y0) * 0.5), mid = vec2(0.0, (y0 + y1) * 0.5); const float rc = 0.02;
                    vec3 wall = tone == 0 ? vec3(0.50, 0.47, 0.42) : tone == 1 ? vec3(0.45, 0.38, 0.30) : tone == 2 ? vec3(0.37, 0.18, 0.13) : tone == 3 ? vec3(0.25, 0.145, 0.115) : tone == 4 ? vec3(0.45, 0.33, 0.22) : tone == 5 ? vec3(0.32, 0.35, 0.31) : tone == 6 ? vec3(0.29, 0.33, 0.38) : vec3(0.39, 0.375, 0.36); wall *= 0.92;
                    c = wall * (0.96 + 0.08 * noise(pos * 0.06)) * (0.62 + 0.38 * smoothstep(0.0, 9.0, pos.y)); gloss = 0.085; top = 0.62; rough = 0.03; // polished stone, smooth like the cars
                    if (!street) {
                        vec2 a1 = abs(vec2(x, y) - mid) - hb + rc; float d = rc - length(max(a1, 0.0)) - min(max(a1.x, a1.y), 0.0), open = soft(0.0, d, px); vec2 p2 = vec2(x, y) + vec2(ray.x * sx, ray.y) / max(ray.z, 0.22) * 0.30, a2 = abs(p2 - mid) - hb + rc; float d2 = rc - length(max(a2, 0.0)) - min(max(a2.x, a2.y), 0.0), pane = soft(0.0, d2, px) * open, h1 = hash(vec3(id, seed + 2.0)), h2 = fract(h1 * 23.0), h3 = fract(h1 * 91.0);
                        float sill = soft(y0 - 0.09, y, px) * (1.0 - soft(y0, y, px)) * step(abs(x), hw + 0.08); c = mix(c, wall * 1.35, sill * fade); c *= 1.0 - 0.30 * smoothstep(0.40, 0.0, y0 - 0.09 - y) * step(y, y0 - 0.09) * step(abs(x), hw + 0.05) * close; float jn = abs(y - 3.14); c *= 1.0 - 0.28 * (1.0 - soft(0.014, jn, px)) * (1.0 - smoothstep(0.04, 0.12, px)); // a slim sill, and one fine joint per floor
                        vec3 side1 = wall * (p2.y > y1 ? 0.16 : p2.y < y0 ? 0.62 : 0.34); c = mix(c, side1, open * (1.0 - pane) * fade); // the reveal
                        float lit = step(0.70, h1), cloth = soft(hw * (0.42 + 0.4 * h2), abs(p2.x), px + 0.03) * step(0.25, h3), down = soft(y1 - (y1 - y0) * (h2 > 0.55 ? h3 * 0.75 : 0.0), p2.y, px); vec3 hue = h3 > 0.86 ? vec3(0.55, 0.72, 1.0) : mix(vec3(1.0, 0.60, 0.28), vec3(1.0, 0.80, 0.54), h2); vec3 in1 = vec3(0.030, 0.034, 0.042);
                        if (lit > 0.5) { vec2 lp = (p2 - vec2(hw * (h2 - 0.5) * 0.9, y1 - 0.75)) * vec2(0.75, 0.70); float lum = (0.34 + 0.80 * exp(-dot(lp, lp) * 1.5)) * mix(0.75, 1.0, smoothstep(0.0, 0.45, d2)); in1 = hue * mix(vec3(0.95, 0.78, 0.62), vec3(1.05, 1.02, 0.95), smoothstep(0.4, 1.1, lum)) * lum * 0.80; } // a soft lamp behind frosted glass
                        else { in1 = mix(in1, vec3(0.10, 0.098, 0.096), cloth * 0.8); in1 = mix(in1, vec3(0.16, 0.155, 0.145), down * 0.9); }
                        float fr3 = 1.0 - soft(0.055, d2, px); if (wt != 3) fr3 = max(fr3, 1.0 - soft(0.026, abs(p2.x - (wt == 2 ? -hw * 0.34 : 0.0)), px)); if (wt == 0 || wt == 3) fr3 = max(fr3, 1.0 - soft(0.024, abs(p2.y - y0 - 0.62), px)); 
                        vec3 wood = vec3(0.055, 0.057, 0.064); float seeIn = pane * (1.0 - fr3 * fade); vec3 pane1 = mix(in1, wood, fr3 * fade); c = mix(c, mix(pane1, in1, 1.0 - fade), pane); e = max(e, 0.42 * lit * seeIn); gloss = mix(0.085, 0.32 - 0.18 * lit, seeIn); top = mix(0.62, 0.97, seeIn); rough = 0.012; n = normalize(n + (t * (h2 - 0.5) * 0.03 + vec3(0, (h3 - 0.5) * 0.02, 0)) * seeIn * fade); c *= 1.0 + 0.55 * lit * seeIn; }
                    } }
            if (m == 181) { // drivable glass front: fine white bars, floors seen behind the glass. In the mall: white panels with light strips.
                vec2 g = vec2(col.r * 7.97, col.g * 28.33), f = fwidth(g) + 1e-5; float m4 = mod(g.x, 8.0), l0 = min(m4, 8.0 - m4) * 2.0, bar = (1.0 - smoothstep(0.07, 0.07 + f.x * 3.0, l0)) * (1.0 - smoothstep(0.8, 2.5, f.x)), /* one bar every four pieces of road: closer ones would strobe at speed */ l1 = abs(fract(g.y / 3.6 - 0.5) - 0.5) * 3.6, sill = (1.0 - smoothstep(0.07, 0.07 + f.y * 1.5, l1)) * (1.0 - smoothstep(0.6, 1.8, f.y));
                if (col.b > 0.5) { float l2 = abs(fract(g.y / 4.2 - 0.5) - 0.5) * 4.2; c = vec3(0.86, 0.88, 0.91) * (1.0 - 0.25 * max(bar * 0.6, (1.0 - smoothstep(0.03, 0.03 + f.y * 1.5, abs(fract(g.y / 2.1) - 0.5) * 2.1)) * 0.5)); float s2 = smoothstep(0.16 + f.y, 0.16, l2); c = mix(c, vec3(1.0, 0.93, 0.80), s2); e = max(e, s2 * 0.5); gloss = 0.14; top = 0.8; rough = 0.0; }
                else { vec3 S = vec3(0, 1, 0) - n * n.y; float sl = length(S); S /= max(sl, 1e-3); /* straight up along the glass, from the smooth normal: no jumps between triangles */ float deep = g.y + 2.6 * clamp(dot(-v, S) / max(dot(v, n), 0.30), -2.5, 2.5) * smoothstep(0.15, 0.7, sl), k = fract(deep / 3.6), w = fwidth(deep / 3.6) + 1e-4; float slab = smoothstep(0.13 + w, 0.13, k) * (1.0 - smoothstep(0.3, 1.0, w)), lamp = smoothstep(0.05 + w, 0.05, abs(k - 0.90)) * (1.0 - smoothstep(0.15, 0.6, w));
                    c = mix(vec3(0.27, 0.40, 0.48), vec3(0.42, 0.56, 0.63), k); c = mix(c, vec3(0.17, 0.24, 0.29), slab * 0.7); c += vec3(0.62, 0.44, 0.24) * lamp * step(0.45, hash(vec3(floor(deep / 3.6), 4.0, 2.0))); c *= 0.80; float line = max(bar * 0.85, sill * 0.80); c = mix(c, vec3(0.13, 0.145, 0.165), line); gloss = mix(0.40, 0.16, line); top = 0.97; rough = 0.006; } }
            if (m == 183 && theme == 1) { // ice cave: scalloped blue ice with cracks inside, lit from deep within
                float ve = probe < 0.5 && dist < 160.0 ? veins(pos, refract(-v, n, 0.76), dist) : 0.1, w1 = fbm(pos * 0.16), deep = smoothstep(0.50, 0.80, fbm(pos * 0.085 + 7.0)); vec3 sc = vec3(noise(pos * 0.42), noise(pos * 0.42 + 9.0), noise(pos * 0.42 + 17.0)) - 0.5; n = normalize(n + sc * 0.62);
                c = mix(vec3(0.05, 0.19, 0.30), vec3(0.16, 0.44, 0.58), smoothstep(0.25, 0.75, w1)); c = mix(c, vec3(0.74, 0.92, 1.0), ve * 0.65); add = vec3(0.012, 0.055, 0.095) + vec3(0.05, 0.36, 0.52) * deep * (0.55 + 0.45 * w1) + vec3(0.05, 0.16, 0.20) * ve; gloss = 0.13; top = 0.9; rough = 0.03; }
            else if (m == 183) { // round tunnel: cream tiles up to shoulder height, a green band, plain concrete above and two rows of warm lamps
                float u = col.r * 7.97, y = col.g * 36.43; vec2 f = vec2(fwidth(u), fwidth(y)) + 1e-5; float d = min(u, 8.0 - u) * 2.0, low = step(y, 9.0), zz = 0.0; vec2 tl = vec2(u * 2.0, y / 0.75), ft = fwidth(tl) + 1e-4, lt = abs(fract(tl - 0.5) - 0.5); float tile = max(1.0 - smoothstep(0.03, 0.03 + ft.x, lt.x), 1.0 - smoothstep(0.04, 0.04 + ft.y, lt.y)) * (1.0 - smoothstep(0.2, 0.6, max(ft.x, ft.y))) * low, joint = (1.0 - smoothstep(0.03, 0.03 + f.x * 1.5, abs(fract(u * 0.5) - 0.5) * 2.0)) * (1.0 - low) * (1.0 - smoothstep(0.2, 0.7, f.x));
                float lamp = step(abs(mod(u, 4.0) - 2.0), 0.45) * step(abs(y - 20.5), 0.32), dd = length(vec2((mod(u, 4.0) - 2.0) * 1.2, (y - 20.5) * 0.35)); c = low > 0.5 ? vec3(0.92, 0.88, 0.74) : vec3(0.58, 0.56, 0.52); c *= 1.0 - 0.05 * tile - 0.12 * joint; c = mix(c, vec3(0.20, 0.38, 0.30), smoothstep(0.55 + f.y, 0.55, abs(y - 9.3))); c *= vec3(1.10, 0.94, 0.74) * (1.05 + 1.1 * exp(-dd * 0.45)); c = mix(c, vec3(1.0, 0.86, 0.62), lamp); e = lamp; gloss = low > 0.5 ? 0.10 : 0.02; top = 0.4; rough = 0.02; }
            if (m == 231 && int(col.b * 255.0 + 0.5) % 16 != 0) { // shop on the street: a dark frame, warm light inside, or the shutter is down
                int b3 = int(col.b * 255.0 + 0.5); float seed = float(b3 / 16), kind = float(b3 % 16), x = (col.r - 0.5) * 8.6, y = col.g * 4.9, px = max(fwidth(x), fwidth(y)) * 0.8 + 1e-4; vec3 t = vec3(-n.z, 0.0, n.x); float sg = sign(dot(dFdx(pos), t) * dFdx(x) + dot(dFdy(pos), t) * dFdy(x)); vec3 ray = vec3(dot(-v, t) * sg, -v.y, max(dot(v, n), 0.05)); vec3 dark = vec3(0.060, 0.062, 0.066); vec2 a1 = abs(vec2(x, y - 2.06)) - vec2(3.95, 1.62) + 0.03; float d = 0.03 - length(max(a1, 0.0)) - min(max(a1.x, a1.y), 0.0), open = soft(0.0, d, px); c = mix(dark * 1.6, dark, soft(-0.25, d, px)); gloss = 0.04; top = 0.25; rough = 0.02;
                if (kind > 10.5) { c = mix(c, vec3(0.030, 0.034, 0.042), open); gloss = mix(gloss, 0.40, open); top = mix(top, 0.95, open); } // closed: dark glass
                else { vec2 p2 = vec2(x, y) + ray.xy / max(ray.z, 0.22) * 0.18; float mull = max(1.0 - soft(0.05, d, px), 1.0 - soft(0.03, abs(x), px)); vec2 b2 = vec2(x, y) + ray.xy * (2.4 / max(ray.z, 0.12)); vec3 hue = mix(vec3(1.0, 0.66, 0.34), vec3(1.0, 0.84, 0.62), fract(kind * 0.37)); // frosted glass: soft lamps and soft shapes behind it, nothing sharp
                    float r1 = hash(vec3(seed, kind, 1.0)), r2 = hash(vec3(seed, kind, 2.0)), r3 = hash(vec3(seed, kind, 3.0)); vec2 l1 = (b2 - vec2(-2.1 + r1 * 1.0, 2.75 + r2 * 0.3)) * vec2(0.40, 0.50), l2 = (b2 - vec2(1.2 + r2 * 1.4, 2.65 + r3 * 0.4)) * vec2(0.38, 0.48); float lamp = exp(-dot(l1, l1)) + (0.55 + 0.45 * r3) * exp(-dot(l2, l2)), body = 0.24 + 0.16 * smoothstep(0.4, 3.4, y);
                    float s1 = smoothstep(0.55, -0.45, b2.y - 1.35 - 0.5 * r2) * smoothstep(1.9, 0.5, abs(b2.x - (r1 - 0.5) * 4.6)), s2 = smoothstep(0.5, -0.4, b2.y - 1.0 - 0.3 * r1) * smoothstep(1.5, 0.3, abs(b2.x + (r3 - 0.3) * 4.4)); float lum = (body + 0.50 * lamp) * (1.0 - 0.45 * max(s1, s2)) * mix(0.72, 1.0, smoothstep(0.0, 0.9, d)); vec3 in1 = mix(hue * vec3(1.0, 0.80, 0.58), mix(hue, vec3(1.0, 0.90, 0.72), 0.30), smoothstep(0.35, 1.1, lum)) * lum * 1.0; c += hue * vec3(0.26, 0.17, 0.09) * exp(min(d, 0.0) * 4.5) * (1.0 - open); // its light also touches the frame
                    c = mix(c, mix(in1, dark, mull), open); e = 0.48 * open * (1.0 - mull); gloss = mix(gloss, 0.12, open); top = mix(top, 0.97, open); } }
            else if (m == 231) { // shop window in the mall: shelves behind glass, a glowing band with the shop's colour above
                float seed = floor(col.b * 15.99), y = col.g * 4.9, x = col.r * 12.0; vec2 f = fwidth(vec2(x, y)) + 1e-4; vec3 t = vec3(-n.z, 0.0, n.x); float sg = sign(dot(dFdx(pos), t) * dFdx(x) + dot(dFdy(pos), t) * dFdy(x)); vec3 ray = vec3(dot(-v, t) * sg, -v.y, max(dot(v, n), 0.05)), hue = 0.5 + 0.5 * cos(6.2832 * (hash(vec3(seed, 1.0, 7.0)) + vec3(0.0, 0.33, 0.67))); hue = mix(vec3(0.92, 0.74, 0.52), hue, 0.12);
                float tt = 2.6 / ray.z; vec2 b2 = vec2(x, y) + ray.xy * tt; vec3 in1 = room(vec2(x, y), vec2(12.0, 4.0), 5.0, ray, seed, mix(vec3(0.95, 0.93, 0.89), hue, 0.25)); float shelf = step(0.0, b2.x) * step(b2.x, 12.0) * step(0.3, b2.y) * step(b2.y, 2.5) * step(0.35, fract(b2.x / 4.0 + 0.1)); vec2 c2 = vec2(b2.x * 2.6, b2.y * 1.4); vec3 good = 0.45 + 0.4 * vec3(hash(vec3(floor(c2), seed)), hash(vec3(floor(c2), seed + 1.0)), hash(vec3(floor(c2), seed + 2.0))); good = mix(good, hue, 0.5); float item = step(0.12, fract(c2.x)) * step(fract(c2.y), 0.72); in1 = mix(in1, mix(vec3(0.60, 0.58, 0.55), good, item), shelf);
                float top1 = smoothstep(3.98, 4.0, y); c = mix(in1, vec3(0.18, 0.19, 0.22), top1); float band = top1 * 0.7 * smoothstep(0.30, 0.26, abs(y - 4.45)) * smoothstep(3.2, 3.15, abs(x - 6.0)); c = mix(c, hue * 1.1, band); e = max(e, band * 0.6 + (1.0 - top1) * 0.42); c *= mix(vec3(0.84, 0.70, 0.54), vec3(1.0), top1); float fr2 = 1.0 - smoothstep(0.05, 0.05 + f.x, abs(fract(x / 3.0 + 0.5) - 0.5) * 3.0); c = mix(c, vec3(0.20, 0.21, 0.24), fr2 * (1.0 - top1)); gloss = 0.05; top = 0.5; rough = 0.0; }
            if (m >= 232 && m <= 234) { // lettering from the sign sheet. 232 lit letters on a wall, 233 neon tubes on a dark board, 234 a printed board lit from above
                int id = int(col.b * 255.0 + 0.5); vec2 uv = (vec2(float(id % 4), float(id / 4)) + vec2(col.r, 1.0 - col.g)) / vec2(4.0, 16.0); vec2 tx = texture(signs, uv).rg; int hk = id % 5; vec3 hue = hk == 0 ? vec3(1.0, 0.20, 0.13) : hk == 1 ? vec3(1.0, 0.60, 0.22) : hk == 2 ? vec3(0.26, 0.82, 0.80) : hk == 3 ? vec3(1.0, 0.84, 0.62) : vec3(1.0, 0.34, 0.30);
                if (m == 232) { c = vec3(0.085, 0.088, 0.098) + hue * tx.g * 0.35; c = mix(c, mix(hue, vec3(1.0, 0.95, 0.88), 0.35) * 1.25, tx.r); e = max(tx.r, tx.g * 0.5); }
                else if (m == 233) { c = vec3(0.030, 0.030, 0.036) + hue * tx.g * 0.75; c = mix(c, mix(hue, vec3(1.0), 0.45) * 1.7, tx.r); e = max(tx.r, tx.g * 0.8); float rim = min(min(col.r, 1.0 - col.r) * 4.0, min(col.g, 1.0 - col.g)); c += hue * 0.8 * smoothstep(0.05, 0.03, abs(rim - 0.07)); }
                else { vec3 board = hk == 0 ? vec3(0.34, 0.07, 0.06) : hk == 1 ? vec3(0.05, 0.17, 0.12) : hk == 2 ? vec3(0.07, 0.12, 0.20) : hk == 3 ? vec3(0.09, 0.09, 0.10) : vec3(0.42, 0.37, 0.28); c = mix(board, hk == 4 ? vec3(0.09, 0.07, 0.06) : vec3(0.88, 0.85, 0.78), tx.r) * (0.75 + 0.9 * col.g * col.g); e = 0.45; }
                gloss = 0.03; top = 0.3; rough = 0.02; }
            if (m == 205) { c *= 0.95 + 0.07 * smoothstep(0.3, 0.7, noise(vec3(pos.xz * 0.035, 1.0))); gloss = 0.01; top = 0.10; rough = 0.1; }
            if (m == 204 || m == 240 && col.r > 0.7) { gloss = m == 240 ? 0.16 : 0.08; top = 0.8; rough = 0.02; }
            if (m == 245) { float k = 1.0 / (1.0 + dist * 0.012); vec2 q = pos.xz * 0.16; n = normalize(vec3((noise(vec3(q * 1.3, time * 0.5)) - 0.5) * 0.34 + (noise(vec3(q * 5.0, time * 0.9)) - 0.5) * 0.20, 1.0 / max(k, 0.12) * 0.45 + 0.4, (noise(vec3(q * 1.3 + 40.0, time * 0.5)) - 0.5) * 0.34 + (noise(vec3(q * 5.0 + 40.0, time * 0.9)) - 0.5) * 0.20)); gloss = 0.05; top = 0.9; rough = -1.0; }
            if (m == 200 || m == 240 && theme != 4 && theme > 1 || m == 220) { vec2 g = abs(n.y) > 0.5 ? pos.xz : abs(n.x) > abs(n.z) ? pos.zy : pos.xy; float l = max(0.5 * grid(g * 0.5, 0.012), grid(g * 0.1, 0.006)); c = mix(c, theme == 3 ? vec3(0.42, 0.62, 1.0) : m == 240 ? vec3(0.86, 0.90, 0.98) : m == 220 || theme == 1 ? c * 0.72 : vec3(1.0), l * (m == 240 ? 0.20 : theme == 3 ? 0.30 : 0.42)); }
            if (glowPass > 0.5) { o = vec4((c * e * 0.8 + c * glow + sunCol() * spark * 1.1) * (1 - far), 1); return; }
            if (m == 191) { // clear ice: what stands behind it is seen through it, bent and tinted blue by the way the light goes inside
                vec3 wob = vec3(noise(pos * 0.7), noise(pos * 0.7 + 7.0), noise(pos * 0.7 + 15.0)) - 0.5; n = normalize(n + wob * 0.16); if (dot(n, v) < 0.02) n = normalize(n + v * (0.02 - dot(n, v) + 0.02)); vec3 rd = refract(-v, n, 0.76); float fr = 0.03 + 0.97 * pow(1.0 - max(dot(n, v), 0.0), 5.0), ve = probe > 0.5 || coarse > 0.5 ? 0.15 : veins(pos, rd, dist), lit = max(dot(n, SUN), 0.0); if (lit > 0.0 && probe < 0.5) lit *= shade(pos, n);
                float way = 7.0; vec3 back = mirror(rd, -1.0) * 0.8; if (through > 0.5) { vec2 u0 = gl_FragCoord.xy / screen; float z0 = 800.0 / (1600.25 - (gl_FragCoord.z * 2.0 - 1.0) * 1599.75), zb = depthAt(u0); vec2 off2 = -vec2(dot(n, camR), dot(n, camU)) * vec2(screen.y / screen.x, 1.0) * clamp((zb - z0) * 0.9, 0.3, 4.0) / max(z0, 4.0) * 0.55; vec2 u1 = clamp(u0 + off2, 0.002, 0.998); if (depthAt(u1) < z0) u1 = u0; way = clamp(depthAt(u1) - z0, 0.0, 9.0);
                    back = vec3(0); for (int i = 0; i < 6; i++) { float a = float(i) * 2.4, q = sqrt(float(i) / 6.0) * 0.006; vec2 u2 = clamp(u1 + vec2(cos(a) * screen.y / screen.x, sin(a)) * q, 0.002, 0.998); back += min(textureLod(behind, depthAt(u2) < z0 ? u1 : u2, 0.0).rgb, 3.0); } back /= 6.0; }
                vec3 body = vec3(0.17, 0.37, 0.46) * (ambient() * 1.3 + sunCol() * (0.25 + 0.35 * max(dot(-v, SUN), 0.0) + 0.30 * lit)); vec3 pass1 = exp(-vec3(0.125, 0.040, 0.026) * (1.0 + way)); vec3 r = back * pass1 * 1.08 + body * (1.0 - exp(-0.045 * (1.0 + way)));
                vec3 cut = floor(pos * 0.42 + rd * 1.1), kk = normalize(vec3(hash(cut), hash(cut + 3.0), hash(cut + 8.0)) - 0.5); r = mix(r, mirror(reflect(rd, kk), coarse > 0.5 ? 0.0 : 0.02) * vec3(0.72, 0.92, 1.0), 0.20); // light thrown about by older breaks inside
                float ed = min(col.r, min(col.g, col.b)), ew = fwidth(ed); r = mix(r, vec3(0.80, 0.93, 1.0) * (ambient() * 1.1 + sunCol() * (0.15 + 0.5 * lit)), (smoothstep(0.014 + ew, 0.0, ed) * 0.38 + smoothstep(0.16, 0.0, ed) * 0.20 * noise(pos * 3.0)) * step(0.0001, ew)); // frosted edges
                r = mix(r, vec3(0.72, 0.90, 0.98) * (ambient() + sunCol() * (0.20 + 0.5 * lit)), ve * 0.80);
                r += vec3(0.30, 0.44, 0.50) * pow(1.0 - max(dot(n, v), 0.0), 2.0) * 0.18; r = mix(r, mirror(reflect(-v, n), coarse > 0.5 ? 0.0 : 0.012), fr); r += sunCol() * pow(max(dot(n, normalize(v + SUN)), 0.0), 260.0) * 1.6 * step(0.001, lit);
                float sn = smoothstep(0.66, 0.82, flat0.y + 0.30 * (fbm(pos * 0.5) - 0.5)); r = mix(r, vec3(0.80, 0.855, 0.94) * (ambient() * 1.08 + sunCol() * lit * 0.74), sn); o = vec4(mix(r, sky(normalize(vec3(-v.x, max(-v.y, 0.0) * 0.3, -v.z))) * mix(vec3(1.0), vec3(0.26, 0.38, 0.56), pit), far), 1.0); return; }
            float sun = max(0, dot(n, SUN)); if (sun > 0.0 && probe < 0.5) sun *= shade(pos, n); float fr = gloss + top * (1 - gloss) * pow(1 - max(dot(n, v), 0), 5.0); vec3 light = ambient() * (0.86 + 0.24 * n.y) + sunCol() * sun * 0.74 + (theme == 4 && probe < 0.5 && dist < 190.0 && e < 0.5 ? lampLight(pos, n) : vec3(0)) + (probe < 0.5 && e < 0.5 ? dynLight(pos, n) : vec3(0)) + spill * vec3(1.5, 0.92, 0.48), h = normalize(v + SUN);
            vec3 r = c * mix(light, vec3(1.15), e) + c * glow; if (e < 0.5) {
                vec3 R = mirror(reflect(-v, n), fr < 0.05 || coarse > 0.5 ? min(rough, 0.001) : rough); float k = (road || m == 202 || m == 203 || m == 190 && n.y > 0.8 || m == 208 && gloss > 0.07) && planar > 0.5 ? 1 - smoothstep(0.25, 1.3, abs(off)) : 0.0; // the road shows a true mirror image, slightly softened
                if (k > 0.0) { vec2 uv = gl_FragCoord.xy / screen; vec3 q = vec3(0); float w = 0.0; for (int i = -3; i <= 3; i++) for (int j = -1; j <= 1; j++) { float g = exp(-float(i * i) * 0.22 - float(j * j) * 0.5); q += g * textureLod(mirrorMap, uv + vec2(float(j) * mix(0.0022, 0.0007, wet), float(i) * mix(0.0080, 0.0018, wet)), mix(2.0, 0.5, wet)).rgb; w += g; } R = mix(R, q / w, k); }
                r = mix(r, R, clamp(fr, 0, 0.9)); } r += step(e, 0.49) * sunCol() * pow(max(dot(n, h), 0), 220.0) * gloss * (dull > 0.0 ? 0.0 : 1.5) * step(0.01, sun) + step(e, 0.49) * sunCol() * dull * sun * pow(max(dot(n, h), 0), 14.0);
            r += add + sunCol() * spark * 1.5 * (0.35 + 0.65 * step(0.02, sun)); o = vec4(mix(r, sky(normalize(vec3(-v.x, max(-v.y, 0.0) * 0.3, -v.z))) * mix(vec3(1.0), vec3(0.26, 0.38, 0.56), pit), far), cover > 0.5 ? seen : 1.0);
        }
        """;
    // part 0 ice body, 1 cabin with windows, 2 black trim, 3 tyre, 4 rim, 5 headlight, 6 tail light, 7 ice shards, 8 weapons
    public const string Car = "#version 330\n" + Noise + SkyFn + ShadowFn + """
        in vec3 pos; in vec3 nor; in vec3 lp; in vec3 ln; out vec4 o;
        uniform vec3 eye; uniform vec3 tint; uniform int part; uniform float flash; uniform float glowPass; uniform float brake; uniform float time; uniform float emit; uniform samplerCube env; uniform vec4 colDiffuse; uniform vec3 eyeLocal; uniform float fade; uniform int kind; uniform sampler2D word; uniform vec4 win; uniform vec4 win2; uniform float steel; uniform float ride; uniform float row;
        float fine = 0.001; // how much of the car one pixel covers, in metres
        float lettering(vec2 q, float row) { return q.x > 0.0 && q.x < 1.0 && q.y > 0.07 && q.y < 0.93 ? textureLod(word, vec2(q.x, (q.y + 12.0 - row) / 13.0), max(0.0, log2(fine * 1700.0) + (row > 2.5 ? 1.6 : 0.0))).a : 0.0; } // rows of the lettering: police, taxi, ambulance, number of the cab
        // A snowflake print: six arms with two pairs of side branches and a small hexagon.
        float seg(vec2 p, vec2 a, vec2 b) { vec2 q = p - a, d = b - a; return length(q - d * clamp(dot(q, d) / dot(d, d), 0.0, 1.0)); }
        float flake(vec2 q, float r) {
            float f = (fwidth(q.x) + fwidth(q.y)) * 0.6 + 1e-4, a = atan(q.y, q.x), k = 1.0471976; a = abs(a - k * floor(a / k + 0.5)); vec2 p = vec2(cos(a), sin(a)) * length(q) / r;
            float d = min(seg(p, vec2(0.16, 0), vec2(0.96, 0)), min(seg(p, vec2(0.42, 0), vec2(0.60, 0.25)), seg(p, vec2(0.68, 0), vec2(0.82, 0.19)))) - 0.042; d = min(d, abs(p.x - 0.20) - 0.035 + step(0.24, p.y)); return 1.0 - smoothstep(-f, f, d * r);
        }
        float line(float d, float w) { float f = fwidth(d) + 1e-4; return 1 - smoothstep(w, w + f * 1.5, abs(d)); }
        // Street lamps gliding over the paint as the car drives underneath.
        vec3 lampGleam(vec3 p, vec3 n, vec3 v) { float s = 0.0; for (int i = 0; i < 10; i++) { if (lamps[i].w <= 0.0) continue; vec3 d = lamps[i].xyz - p; float l2 = dot(d, d); if (l2 > 1600.0) continue; float k = max(dot(n, normalize(v + d / sqrt(l2))), 0.0); s += lamps[i].w * (pow(k, 420.0) * 1.5 + pow(k, 46.0) * 0.16) * smoothstep(1600.0, 200.0, l2); } return s * vec3(1.7, 1.15, 0.66); }
        vec3 refl(vec3 n, vec3 v) { vec3 c = texture(env, reflect(-v, n)).rgb; return c * 1.05 + pow(max(c - 0.55, 0.0), vec3(2.0)) * 1.6; }
        void main() {
            if (fade > 0.5) { float nd = distance(eye, pos); if (nd < 4.4 && fract(52.9829189 * fract(dot(floor(gl_FragCoord.xy), vec2(0.06711056, 0.00583715)))) > smoothstep(2.2, 4.4, nd)) discard; } // cars right in front of the camera dissolve
            { vec3 px = fwidth(lp); fine = max(px.x, max(px.y, px.z)); } vec3 n = normalize(nor), v = normalize(eye - pos), l = normalize(ln), vl = normalize(eyeLocal - lp); float z = abs(lp.z), nv = max(dot(n, v), 0.0), glow = 0; vec3 c, emission = vec3(0); float gloss, metal = 0, spec = 500.0, top = 1.0, shine = 1.0;
            float glass = 0;
            if (part == 1) { float x0 = win.x - lp.y * win.y, x1 = win.z + lp.y * win.w, aa = fwidth(lp.y) * 1.5 + 0.004, w = win2.x - lp.y * win2.y;
                float yb = smoothstep(win2.z, win2.z + aa, lp.y) * (1 - smoothstep(win2.w, win2.w + aa, lp.y)), sd = smoothstep(0.55, 0.62, abs(l.z)) * smoothstep(0.0, aa, x0 - 0.13 - lp.x) * smoothstep(0.0, aa, lp.x - x1 - 0.20) * (1 - line(lp.x + 0.42, 0.028));
                float fb = smoothstep(0.60, 0.52, abs(l.z)) * smoothstep(0.25, 0.33, abs(l.x)) * smoothstep(0.0, aa, w - 0.075 - (lp.x > 0 ? 0.10 * pow(clamp((lp.x - 0.2) / 0.8, 0, 1), 2.0) : 0.0) - z); glass = yb * max(sd, fb); }
            if (part == 0 || part == 1) {
                // Glossy paint in ice colours with printed artwork: snowflakes and sharp frost stripes.
                vec3 white = vec3(0.90, 0.95, 1.0), navy = mix(tint * 0.10, vec3(0.02, 0.05, 0.12), 0.5), paint = mix(tint * 0.50, tint * 0.72, smoothstep(0.3, 1.1, lp.y)); c = paint; float up = smoothstep(0.55, 0.75, l.y), side = smoothstep(0.55, 0.75, abs(l.z));
                float aw = fwidth(lp.x) + 1e-4, x = lp.x + (lp.y - 0.7) * 1.1; // slanted graphics along the doors, flowing backwards
                float band = 0.0; for (int i = 0; i < 4; i++) { float a = -0.55 - float(i) * 0.36, wd = 0.26 - float(i) * 0.055; band = max(band, smoothstep(a - wd, a - wd + aw, x) * (1 - smoothstep(a, a + aw, x))); } c = mix(c, white, band * side * (part == 0 ? 1.0 : 0.0));
                float sill = (1 - smoothstep(0.50, 0.50 + fwidth(lp.y) * 1.5 + 1e-4, lp.y - 0.05 * smoothstep(1.2, -1.2, lp.x))) * side; c = mix(c, navy, sill * (part == 0 ? 1.0 : 0.0));
                if (part == 0) { c = mix(c, white, flake(vec2(lp.x - 1.30, lp.z), 0.46) * up); c = mix(c, white, flake(vec2(lp.x - 0.06, lp.y - 0.745), 0.215) * side); float st = (1 - smoothstep(0.055, 0.055 + fwidth(lp.z) + 1e-4, abs(z - 0.60 + 0.10 * (lp.x - 0.8)))) * step(0.85, lp.x); c = mix(c, navy, st * up); }
                else { float st = 1 - smoothstep(0.05, 0.05 + fwidth(lp.z) + 1e-4, abs(z - 0.30)); c = mix(c, white, st * up * (1 - glass)); }
                if (kind == 1) { // patrol car: black and white, the player's colour as a stripe
                    vec3 black = vec3(0.018, 0.020, 0.028); float door = smoothstep(-0.78, -0.78 + aw, lp.x) * (1 - smoothstep(0.72, 0.72 + aw, lp.x)); c = black;
                    if (part == 0) { c = mix(c, white * 0.92, door * side); float ay = fwidth(lp.y) + 1e-4; c = mix(c, tint * 0.85, side * smoothstep(0.525, 0.525 + ay, lp.y) * (1 - smoothstep(0.585, 0.585 + ay, lp.y)));
                        vec2 q = vec2((lp.x + 0.03) * sign(lp.z) / 1.16 + 0.5, (lp.y - 0.655) / 0.20); if (side > 0.5) c = mix(c, vec3(0.02, 0.05, 0.14), lettering(q, 0.0));
                        q = vec2(-lp.z / 1.15 + 0.5, (1.50 - lp.x) / 0.30); if (up > 0.5) c = mix(c, white, lettering(q, 0.0)); c = mix(c, tint * 0.85, up * step(0.9, lp.x) * (1 - smoothstep(0.045, 0.045 + fwidth(lp.z), abs(z - 0.66))));
                        q = vec2(lp.z / 0.80 + 0.5, (lp.y - 0.60) / 0.14); if (l.x < -0.7) c = mix(c, white, lettering(q, 0.0)); }
                    else c = mix(white * 0.92, tint * 0.85, up * (1 - smoothstep(0.11, 0.11 + fwidth(lp.z), z)));
                }
                if (kind == 2) { float ay = fwidth(lp.y) + 1e-4, s2 = part == 0 ? side * smoothstep(0.98, 0.98 + ay, lp.y) * (1 - smoothstep(1.04, 1.04 + ay, lp.y)) : up * (1 - smoothstep(0.16, 0.16 + fwidth(lp.z), z)); c = mix(mix(vec3(0.085, 0.095, 0.11), tint * 0.40, 0.60), tint * 0.72, s2);
                    if (part == 0) { float wing = step(0.66, lp.x) * side * step(0.0, lp.z), boot = up * step(lp.x, -1.40); c = mix(c, vec3(0.085, 0.078, 0.075), max(wing, boot) * 0.0); float e = sin(lp.x * 3.1 + lp.z) * 0.05 + sin(lp.x * 7.7 - lp.z * 2.0) * 0.03; c = mix(c, vec3(0.20, 0.095, 0.05), side * (1 - smoothstep(0.40, 0.54, lp.y + e)) * 0.45); } } // panels from other cars, rust creeping up from below
                if (kind == 3) { // muscle car: one deep colour, two bold stripes from nose to tail, dark sills
                    c = mix(tint * 0.30, tint * 0.52, smoothstep(0.35, 0.95, lp.y)); float az = fwidth(lp.z) + 1e-4, ay = fwidth(lp.y) + 1e-4, st = smoothstep(0.09 - az, 0.09, z) * (1.0 - smoothstep(0.36, 0.36 + az, z)); c = mix(c, vec3(0.66, 0.69, 0.74), st * (l.y > 0.35 ? 1.0 : 0.0));
                    if (part == 0) { c = mix(c, vec3(0.02, 0.022, 0.028), side * (1.0 - smoothstep(0.40, 0.40 + ay, lp.y))); c = mix(c, vec3(0.012, 0.013, 0.016), step(0.7, l.x) * step(1.9, lp.x) * step(0.61, lp.y) * step(lp.y, 0.86) * step(z, 0.87)); } }
                if (kind == 4) { // grand tourer: plain silver, a thin line in the player's colour along the waist
                    c = mix(vec3(0.30, 0.315, 0.33), vec3(0.47, 0.49, 0.51), smoothstep(0.35, 1.0, lp.y)); float ay = fwidth(lp.y) + 1e-4; if (part == 0) { c = mix(c, tint * 0.8, side * smoothstep(0.45 - ay, 0.45, lp.y) * (1.0 - smoothstep(0.468, 0.468 + ay, lp.y))); } }
                if (kind == 5) { // circuit racer: white with the player's colour running back in two bold cuts, a start number on doors and bonnet
                    float az = fwidth(lp.z) + 1e-4, ay = fwidth(lp.y) + 1e-4; c = vec3(0.66, 0.68, 0.71); vec3 deep = mix(tint * 0.45, tint * 0.75, smoothstep(0.35, 1.0, lp.y));
                    if (part == 0) { float cut = side * smoothstep(-0.01, 0.01, lp.y - 0.62 + 0.10 * abs(lp.x)); c = mix(c, deep, clamp(cut, 0.0, 1.0)); c = mix(c, deep, up * smoothstep(0.60 - az, 0.60, z)); c = mix(c, deep, up * (1.0 - smoothstep(0.10, 0.10 + az, z)) * step(0.86, lp.x)); c = mix(c, vec3(0.02, 0.022, 0.03), side * (1.0 - smoothstep(0.33, 0.33 + ay, lp.y))); }
                    else c = mix(c, deep, step(lp.x, -0.10) * smoothstep(0.16 - az, 0.16, z));
                    vec2 q = side > 0.5 ? vec2((lp.x - 0.02) * sign(lp.z), lp.y - 0.50) / 0.13 : vec2(-lp.z, 1.45 - lp.x) / 0.27; if (part == 0 && (side > 0.5 || up > 0.5 && lp.x > 0.7)) { float fw = (fwidth(q.x) + fwidth(q.y)) * 0.7 + 1e-4, r = length(q); if (r < 1.3) { c = mix(c, vec3(0.90), 1.0 - smoothstep(1.0 - fw, 1.0, r)); float d = min(seg(q, vec2(-0.34, 0.52), vec2(0.36, 0.52)), seg(q, vec2(0.36, 0.52), vec2(-0.08, -0.58))); c = mix(c, vec3(0.02), 1.0 - smoothstep(0.11 - fw, 0.11 + fw, d)); } } }
                if (kind == 6) { // motorcycle: the player's colour, a black belly and a white blade between them
                    vec3 deep = mix(tint * 0.42, tint * 0.74, smoothstep(0.45, 1.1, lp.y)); float ay = fwidth(lp.y) + 1e-4, cut = lp.y - 0.60 - 0.26 * lp.x; c = mix(vec3(0.018, 0.020, 0.026), deep, smoothstep(-ay, ay, cut)); c = mix(c, white * 0.9, smoothstep(0.018 - ay, 0.018, cut) * (1.0 - smoothstep(0.050, 0.050 + ay, cut)) * step(0.02, lp.x));
                    float az = fwidth(lp.z) + 1e-4; if (lp.y > 0.9) { c = mix(c, vec3(0.02, 0.022, 0.028), 1.0 - smoothstep(0.050, 0.050 + az, z)); c = mix(c, white * 0.9, smoothstep(0.058, 0.058 + az, z) * (1.0 - smoothstep(0.070, 0.070 + az, z))); }
                    if (lp.x < -0.2) c = mix(c, vec3(0.018, 0.020, 0.026), 1.0 - smoothstep(0.0, 0.01, lp.y - 0.985 + 0.20 * (lp.x + 0.5))); if (length(vec2(lp.x - 0.87, lp.y - 0.385)) < 0.46) c = mix(vec3(0.018, 0.020, 0.026), deep, step(0.0, lp.x - 0.72)); }
                if (kind == 7) { // cab: plain bright yellow, black lettering, a thin line in the player's colour above the sill
                    vec3 ink = vec3(0.020, 0.021, 0.026); float ay = fwidth(lp.y) + 1e-4; c = mix(vec3(0.50, 0.300, 0.004), vec3(0.72, 0.455, 0.008), smoothstep(0.35, 1.1, lp.y));
                    if (part == 0) { c = mix(c, tint * 0.72, side * step(abs(lp.x), 1.95) * smoothstep(0.405 - ay, 0.405, lp.y) * (1.0 - smoothstep(0.430, 0.430 + ay, lp.y))); c *= 1.0 - 0.55 * side * line(lp.y - 0.60, 0.006) * step(abs(lp.x), 1.9);
                        if (side > 0.5) c = mix(c, ink, lettering(vec2((lp.x + 0.03) * sign(lp.z) / 0.92 + 0.5, (lp.y - 0.63) / 0.20), 1.0)); if (l.x < -0.7) { c *= 1.0 - 0.6 * line(lp.y - 0.665, 0.006); } else if (l.x > 0.5) c *= 1.0 - 0.6 * line(lp.y - 0.618, 0.007); } }
                if (kind == 8) { // ambulance: white, a broad band in the player's colour with a red line over it, star and lettering on the box
                    float ay = fwidth(lp.y) + 1e-4; vec3 deep = mix(tint * 0.50, tint * 0.74, smoothstep(0.4, 1.1, lp.y)), red = vec3(0.50, 0.020, 0.024); c = mix(vec3(0.52, 0.54, 0.57), vec3(0.68, 0.70, 0.73), smoothstep(0.4, 1.5, lp.y)); float belt = max(side, step(l.x, -0.7));
                    if (part == 0) { c = mix(c, deep, belt * smoothstep(0.60 - ay, 0.60, lp.y) * (1.0 - smoothstep(0.86, 0.86 + ay, lp.y))); c = mix(c, red, belt * smoothstep(0.885 - ay, 0.885, lp.y) * (1.0 - smoothstep(0.925, 0.925 + ay, lp.y))); c = mix(c, vec3(0.02, 0.022, 0.028), side * (1.0 - smoothstep(0.44, 0.44 + ay, lp.y)));
                        if (lp.y > 1.0 && lp.x < 0.45) { // the box
                            if (side > 0.5) { c = mix(c, red, lettering(vec2((lp.x + 0.94) * sign(lp.z) / 1.62 + 0.5, (lp.y - 1.825) / 0.215), 2.0)); vec2 q = vec2(lp.x + 1.71, lp.y - 1.44) / 0.245; float fw = (fwidth(q.x) + fwidth(q.y)) * 0.7 + 1e-4, d = 9.0; for (int i = 0; i < 3; i++) { float a = float(i) * 1.0471976 + 1.5707963; vec2 e = vec2(cos(a), sin(a)); d = min(d, max(abs(dot(q, e)) - 1.0, abs(dot(q, vec2(-e.y, e.x))) - 0.24)); } c = mix(c, white * 0.9, 1.0 - smoothstep(0.05, 0.05 + fw, d)); c = mix(c, vec3(0.02, 0.12, 0.42), 1.0 - smoothstep(-fw, fw, d)); c = mix(c, deep, smoothstep(1.03 - ay, 1.03, lp.y) * (1.0 - smoothstep(1.085, 1.085 + ay, lp.y))); }
                            else if (l.x > 0.5) c = mix(c, red, lettering(vec2(-lp.z / 1.16 + 0.5, (lp.y - 1.995) / 0.20), 2.0)); else if (l.x < -0.5) c = mix(c, red, lettering(vec2(lp.z / 1.25 + 0.5, (lp.y - 1.915) / 0.15), 2.0)); } } }
                if (kind == 2) { // sun-bleached paint by hand: blotches, bare primer, chips down to rust, and panels that were beaten straight again
                    float w1 = fbm(lp * vec3(2.0, 3.2, 2.0) + 3.0), w2 = noise(lp * 13.0); c *= 1.02 + 0.26 * w1; c = mix(c, vec3(0.235, 0.225, 0.21), smoothstep(0.74, 0.80, w1 + 0.08 * w2) * 0.45 * (1 - glass)); c = mix(c, vec3(0.21, 0.095, 0.045), smoothstep(0.83, 0.88, noise(lp * 4.5 + 11.0) * 0.75 + w2 * 0.30) * 0.35 * (1 - glass));
                    vec3 nd = normalize(n + (vec3(noise(lp * 3.0), noise(lp * 3.0 + 9.0), noise(lp * 3.0 + 17.0)) - 0.5) * 0.07); n = normalize(mix(nd, n, glass)); nv = max(dot(n, v), 0.0); top = mix(0.45, 1.0, glass); spec = mix(60.0, 500.0, glass); shine = mix(0.6, 1.0, glass); }
                gloss = kind == 2 ? 0.07 : kind == 7 ? 0.13 : kind == 4 ? 0.22 : 0.19; if (kind == 8 && lp.y > 1.0 && lp.x < 0.45) { gloss = 0.05; top = 0.4; spec = 90.0; shine = 0.5; } // painted sheet metal, not as shiny as the cab
                float rim = pow(1 - nv, 3.0); c += rim * tint * (kind == 2 ? 0.0 : 0.10);
                float cut = kind > 6 ? 1.86 : 1.97, j0 = line(lp.x - 0.60 + (lp.y - 0.7) * 0.15, 0.006), j1 = line(lp.x + 0.62 + (lp.y - 0.7) * 0.2, 0.006), j2 = line(z - 0.66 + (lp.x - 0.9) * 0.05, 0.006), j3 = line(lp.x - (kind > 6 ? 1.86 : 1.95), 0.006), j4 = line(lp.x + 1.72, 0.006); // widths are measured out here: inside a branch they are noise along its border
                if (part == 0) { float seam = 0; if (z > 0.6 && lp.y > 0.40 && lp.y < 1.03) seam = max(j0, j1); if (l.y > 0.6 && lp.x > 0.9 && lp.x < cut) seam = max(seam, j2); if (l.y > 0.5 && z < 0.66 && lp.y < 1.5) seam = max(seam, max(j3, j4)); c *= 1 - seam * 0.72; gloss *= 1 - seam; }
                if (part == 1) { c = mix(c, vec3(0.015, 0.025, 0.04), glass); gloss = mix(gloss, theme == 9 ? 0.20 : 0.36, glass); c += glass * vec3(0.020, 0.026, 0.036) * (1.0 + 2.0 * smoothstep(0.9, 1.3, lp.y)); emission *= 1 - glass; }
            }
            else if (part == 2) { c = vec3(0.022, 0.024, 0.03); gloss = 0.07; spec = 90.0; }
            else if (part == 3) { float q = length(lp.xy), far = 1.0 - smoothstep(0.006, 0.020, fine), groove = max(line(abs(lp.z) - 0.045, 0.008), max(line(abs(lp.z) - 0.095, 0.006), line(fract(atan(lp.y, lp.x) * 9.549 + abs(lp.z) * 4.0) - 0.5, 0.05) * step(0.095, abs(lp.z)))) * step(0.395, q); c = vec3(0.020) * (1.0 - 0.75 * groove * far) + vec3(0.016) * (line(q - 0.335, 0.004) + line(q - 0.382, 0.003)) * step(0.12, abs(lp.z)) * far; gloss = 0.02 * (1.0 - groove * far); spec = 14.0; }
            else if (part == 4 && kind == 2) { c = vec3(0.13, 0.14, 0.16); gloss = 0.22; metal = 1; }
            else if (part == 4 && kind == 1) { c = vec3(0.42, 0.44, 0.48); gloss = 0.45; metal = 1; }
            else if (part == 4 && kind == 5) { c = vec3(0.07, 0.075, 0.085); gloss = 0.35; metal = 1; }
            else if (part == 4 && kind == 4) { c = vec3(0.62, 0.64, 0.68); gloss = 0.65; metal = 1; }
            else if (part == 4 && kind == 7) { c = vec3(0.16, 0.165, 0.18); gloss = 0.22; metal = 1; }
            else if (part == 4) { c = vec3(0.36, 0.38, 0.41); gloss = 0.50; metal = 1; }
            else if (part == 5 && kind > 6) { // clear lenses: a reflector with two bulbs behind the glass, the outer end amber
                float mid = kind == 7 ? 0.60 : 0.655, end = kind == 7 ? 0.755 : 0.79, cy = kind == 7 ? 0.717 : 0.845, r1 = length(vec2(z - mid + 0.075, (lp.y - cy) * 1.15)), r2 = length(vec2(z - mid - 0.075, (lp.y - cy) * 1.15)), r = min(r1, r2), fl = 0.5 + 0.5 * sin(lp.z * 260.0), am = smoothstep(end - 0.004, end + 0.004, z); c = vec3(0.34, 0.36, 0.40) * (0.55 + 0.45 * fl); c *= 1.0 - 0.7 * smoothstep(0.006, 0.0, abs(r - 0.064));
                emission = vec3(1.0, 0.93, 0.80) * (1.7 * smoothstep(0.046, 0.018, r) + 0.38 * smoothstep(0.066, 0.050, r) + 0.10); c = mix(c, vec3(0.42, 0.13, 0.008) * (0.6 + 0.4 * fl), am); emission = mix(emission, vec3(0.13, 0.035, 0.0), am); gloss = 0.16; glow = 0.9; }
            else if (part == 5 && kind < 6) { // clear lenses with a reflector: projectors over a light strip, twin bulbs, one big round bulb, or four small ones
                vec2 q = vec2(z, lp.y) - (kind == 0 ? vec2(0.535, 0.69) : kind == 1 ? vec2(0.64, 0.76) : kind == 2 ? vec2(0.70, 0.815) : kind == 3 ? vec2(0.745, 0.735) : kind == 4 ? vec2(0.625, 0.705) : vec2(0.80, 0.60)); float gap = kind == 0 ? 0.080 : kind == 1 ? 0.078 : kind == 5 ? 0.034 : 0.0, big = kind == 0 ? 0.040 : kind == 1 ? 0.058 : kind == 2 ? 0.054 : kind == 3 ? 0.072 : kind == 4 ? 0.088 : 0.020;
                vec2 e = vec2(abs(q.x) - gap, kind == 5 ? abs(q.y) - 0.024 : kind == 0 ? q.y - 0.012 : q.y); float r = length(e) / big, flute = 0.5 + 0.5 * sin(lp.z * 260.0) * (1.0 - smoothstep(0.004, 0.012, fine)), away = smoothstep(0.008, 0.030, fine); vec3 lamp = kind == 0 || kind == 5 ? vec3(0.74, 0.90, 1.0) : vec3(1.0, 0.94, 0.82); c = vec3(0.30, 0.32, 0.36) * (0.55 + 0.45 * flute); c *= 1.0 - 0.75 * smoothstep(0.10, 0.0, abs(r - 1.05));
                emission = lamp * (1.75 * smoothstep(0.78, 0.30, r) + 0.42 * smoothstep(1.05, 0.80, r) + 0.14 + 0.45 * away); if (kind == 0) emission += lamp * 1.3 * smoothstep(0.012, 0.006, abs(q.y + 0.052)); if (kind == 1) { float am = smoothstep(0.136, 0.142, q.x); c = mix(c, vec3(0.42, 0.13, 0.008), am); emission = mix(emission, vec3(0.16, 0.045, 0.0), am); } gloss = 0.16; glow = 0.9; }
            else if (part == 5) { float a = 0.5 + 0.5 * sin(lp.z * 120.0); c = vec3(0.7, 0.92, 1.0); emission = vec3(0.62, 0.88, 1.0) * (0.85 + 0.25 * a); gloss = 0.1; glow = 1.0; }
            else if (part == 6) { c = vec3(0.5, 0.02, 0.05); emission = vec3(1.0, 0.07, 0.12) * (0.75 + brake * 0.7) * mix(0.55 + 0.45 * smoothstep(0.06, 0.16, abs(fract(lp.z * 24.0) - 0.5)) + 0.25 * smoothstep(0.36, 0.46, abs(fract(lp.z * 24.0) - 0.5)), 0.95, smoothstep(0.005, 0.014, fine)); gloss = 0.1; glow = 0.8 + brake * 0.6; }
            else if (part == 9) { // the rider's suit: matt black leather with panels in the player's colour, white piping, armour on elbows and knees
                vec3 black = vec3(0.020, 0.021, 0.026), red = tint * 0.50, white = vec3(0.62, 0.65, 0.70); float a = (fwidth(lp.x) + fwidth(lp.y) + fwidth(lp.z)) * 0.6 + 1e-4; c = black; gloss = theme == 9 ? 0.010 : 0.022; spec = 18.0; shine = 0.35; top = 0.35;
                bool boot = lp.y < 0.655 && z > 0.18, glove = lp.x > 0.345 && z > 0.28 && lp.y < 1.1, arm = z > 0.20 && lp.y > 0.97 && lp.x > -0.02, leg = lp.y < 1.06 && !arm; float e = 9.0;
                if (!boot && !glove) {
                    if (!arm && !leg) { e = 0.075 - 0.25 * max(0.0, -lp.x - 0.25) - z; float e2 = z - 0.155 + 0.3 * (lp.x + 0.1); c = mix(c, red, smoothstep(-a, a, max(e, e2))); c = mix(c, white, 1.0 - smoothstep(0.006, 0.006 + a, min(abs(e), abs(e2)))); float belt = lp.y - 1.130 - 0.10 * (lp.x + 0.4); c = mix(black, c, smoothstep(0.0, a, belt)); c = mix(c, white, (1.0 - smoothstep(0.005, 0.005 + a, abs(belt - 0.006))) * step(0.0, max(e, e2))); }
                    else if (arm) { float t = lp.y - 1.155 + 0.25 * (lp.x - 0.14); c = mix(c, red, smoothstep(-a, a, t)); c = mix(c, white, 1.0 - smoothstep(0.007, 0.007 + a, abs(t))); if (length(vec3(lp.x - 0.125, lp.y - 1.030, z - 0.425)) < 0.052) { c = vec3(0.05); gloss = 0.16; } }
                    else { float t = lp.y - 0.895 - 0.30 * lp.x, u = lp.y - 0.975 - 0.30 * lp.x, s = smoothstep(0.10, 0.25, l.z * sign(lp.z)); c = mix(c, red, smoothstep(-a, a, t) * (1.0 - smoothstep(-a, a, u)) * s); c = mix(c, white, (1.0 - smoothstep(0.006, 0.006 + a, min(abs(t), abs(u)))) * s); float k = length(vec3(lp.x - 0.115, lp.y - 0.870, z - 0.365)); if (k < 0.062) { c = red * 1.25; gloss = 0.16; } else if (k < 0.070) c = vec3(0.01); }
                    c *= 0.96 + 0.08 * noise(lp * 120.0); }
                else { c = boot ? vec3(0.028, 0.030, 0.036) : vec3(0.030, 0.031, 0.036); gloss = boot ? 0.05 : 0.015; if (boot) { c = mix(c, white * 0.8, 1.0 - smoothstep(0.008, 0.008 + a, abs(lp.y - 0.60 - 0.3 * (lp.x + 0.3)))); if (lp.y < 0.487) c = vec3(0.008); } else if (lp.x < 0.400) c = mix(c, red, 0.9); }
                c += pow(1.0 - nv, 3.0) * 0.035; }
            else if (part == 10) { // helmet: the player's colour with a white and black stripe, dark mirrored visor
                vec3 q = lp - vec3(0.34, 1.425, 0.0); float open = min(0.050 - abs(q.y - 0.022 + 0.10 * (0.15 - q.x)), q.x - 0.012), a = fwidth(open) + 1e-4, az = fwidth(lp.z) + 1e-4; c = mix(tint * 0.48, tint * 0.78, smoothstep(-0.08, 0.12, q.y)); gloss = 0.19;
                c = mix(c, vec3(0.86, 0.89, 0.94), 1.0 - smoothstep(0.040, 0.040 + az, z)); c = mix(c, vec3(0.02), 1.0 - smoothstep(0.016, 0.016 + az, z)); float low = q.y + 0.060 - 0.20 * q.x; c = mix(vec3(0.020, 0.022, 0.028), c, smoothstep(-a, a, low)); c = mix(c, vec3(0.86, 0.89, 0.94), 1.0 - smoothstep(0.005, 0.005 + a, abs(low)));
                c = mix(c, vec3(0.008), smoothstep(-0.009 - a, -0.009, open)); float vis = smoothstep(0.0, a, open); c = mix(c, vec3(0.010, 0.014, 0.022), vis); gloss = mix(gloss, 0.42, vis); }
            else if (part == 12) { // the roof sign of a taxi: lit from inside, black letters on both sides, black ends
                vec3 lamp = vec3(1.0, 0.66, 0.07); float face = step(0.6, abs(l.x)), ink = face * lettering(vec2(-lp.z * sign(l.x) / 0.66 + 0.5, (lp.y + 0.090) / 0.18), 1.0); ink = max(ink, step(0.355, z)); c = mix(lamp * 0.55, vec3(0.015), ink); emission = lamp * (1.0 - ink) * (0.55 + 0.30 * (1.0 - abs(lp.y) * 4.0)) * emit; gloss = 0.12; glow = 0.5 * emit * (1.0 - ink); }
            else if (part == 13) { c = vec3(0.62, 0.64, 0.66); float face = step(0.6, abs(l.x)), cy = 0.0; c = mix(c, vec3(0.03, 0.10, 0.36), face * max(step(0.041, lp.y - cy), step(lp.y - cy, -0.050))); c = mix(c, vec3(0.02, 0.05, 0.20), face * lettering(vec2(-lp.z * sign(l.x) / 0.27 + 0.5, (lp.y - cy + 0.060) / 0.110), row)); gloss = 0.08; } // number plates
            else if (part == 14) { vec3 lamp = vec3(1.0, 0.90, 0.66); float ink = step(0.5, abs(l.z)) * lettering(vec2((lp.x + 0.01) * sign(l.z) / 0.43 + 0.5, (lp.y - 0.030) / 0.17), 1.0), edge = step(0.5, abs(l.z)) * (step(lp.y, 0.014) + step(0.238, lp.y)); ink = max(ink, clamp(edge, 0.0, 1.0)); c = mix(lamp * 0.6, vec3(0.015), ink); emission = lamp * (1.0 - ink) * 0.62 * emit; gloss = 0.14; glow = 0.35 * emit * (1.0 - ink); } // the lit board on a cab's roof
            else if (part == 15) { float ink = step(0.6, abs(l.x)) * lettering(vec2(-lp.z * sign(l.x) / 0.30 + 0.5, (lp.y + 0.045) / 0.090), 3.0); c = vec3(0.016, 0.017, 0.020); emission = vec3(1.0, 0.92, 0.72) * ink * 0.8; gloss = 0.10; } // its foot with the number
            else if (part == 11) { c = vec3(0.012, 0.016, 0.024); gloss = 0.24; }
            else { c = colDiffuse.rgb; gloss = 0.16; spec = 160.0; emission = c * emit; glow = emit; }
            if (steel > 0.0 && part != 3 && part < 12 && (part < 5 || part > 8)) { float k = steel * (1.0 - glass * 0.6); c = mix(c, vec3(0.80, 0.83, 0.88), k); gloss = mix(gloss, 0.80, k); metal = mix(metal, 1.0, k); spec = mix(spec, 220.0, k); shine = mix(shine, 1.4, k); top = mix(top, 1.0, k); n = normalize(nor); nv = max(dot(n, v), 0.0); emission += k * pow(max(0.0, 1.0 - abs(lp.x - mod(time * 3.2, 7.0) + 3.5 - lp.y * 0.6) * 3.0), 2.0) * vec3(0.55, 0.6, 0.7); glow = k * 0.30 * pow(1.0 - nv, 2.0); } // solid metal with a gleam running over it
            if (glowPass > 0.5) { vec3 g = part == 5 || part == 6 || part == 12 || part == 14 ? emission * glow : part == 8 ? c * glow : mix(vec3(0.4, 0.8, 1.0), tint, 0.5) * glow; o = vec4(max(g, vec3(0.30, 0.13, 0.07) * flash) + (part == 12 ? vec3(0) : vec3(1.0, 0.62, 0.05) * ride * (0.05 + 0.30 * pow(1.0 - nv, 2.0))), 1); return; }
            float f = gloss + top * (1 - gloss) * pow(1 - nv, 5.0), sh = shade(pos, n * 1.7), sun = max(dot(n, SUN), 0.0) * sh, s = sh * pow(max(dot(n, normalize(v + SUN)), 0.0), spec); vec3 R = refl(n, v);
            vec3 dn = fwidth(nor); float rough = dot(dn, dn); s *= 1.0 / (1.0 + rough * 30.0); R = mix(R, min(R, vec3(1.1)), clamp(rough * 12.0 - (theme == 9 ? 0.5 : 0.0), 0.0, 1.0)); if (theme == 9 && part < 2) f = min(1.0, f * 1.35); // thin trims must not sparkle
            vec3 r = c * (ambient() * (theme == 4 ? 1.15 + 0.65 * n.y : 0.9 + 0.3 * n.y) + sunCol() * sun * 0.75 + (theme == 4 ? lampLight(pos, n) * 0.55 + vec3(0.16, 0.20, 0.28) * pow(1.0 - nv, 2.0) : vec3(0)) + dynLight(pos, n) * 0.30) * (1 - metal * 0.6) + R * mix(vec3(1), c * 1.3, metal) * f + sunCol() * s * (gloss * 5.0 + 0.2) * shine + (theme == 4 && part != 3 ? lampGleam(pos, n, v) * min(1.0, gloss * 5.0) * shine : vec3(0)) + emission; r = mix(r, r * 1.5 + vec3(0.42, 0.20, 0.13) * (0.35 + 0.65 * pow(1.0 - max(dot(n, v), 0.0), 2.0)), flash); if (ride > 0.0 && part != 12) { float e = pow(1.0 - max(dot(n, v), 0.0), 2.0), run = smoothstep(0.90, 1.0, sin(lp.x * 5.0 + lp.y * 3.0 - time * 9.0)); r = mix(r, vec3(1.0, 0.64, 0.06) * (0.34 + dot(r, vec3(0.33)) * 0.9), ride * 0.62) + vec3(1.0, 0.68, 0.10) * ride * (0.70 * e + 0.16 * run); } if (theme == 4) { vec3 d = normalize(pos - eye); r = mix(r, sky(normalize(vec3(d.x, max(d.y, 0.0) * 0.3, d.z))), haze(distance(pos, eye), pos.y, 1.0)); } o = vec4(r, 1);
        }
        """;
    // Item symbols: plain white shapes with cut-outs, drawn from exact distances so the edges stay sharp.
    public const string Icon = """
        #version 330
        in vec2 fragTexCoord; out vec4 o; uniform int kind; float a = 0.0;
        float box(vec2 p, vec2 h, float r) { vec2 d = abs(p) - h + r; return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0) - r; }
        float seg(vec2 p, vec2 u, vec2 v, float w) { vec2 q = p - u, e = v - u; return length(q - e * clamp(dot(q, e) / dot(e, e), 0.0, 1.0)) - w; }
        float tri(vec2 p, vec2 u, vec2 v, vec2 w) { vec2 e = v - u, f = w - v, g = u - w; float s = sign(e.x * g.y - e.y * g.x); vec2 x = p - u, y = p - v, z = p - w, i = x - e * clamp(dot(x, e) / dot(e, e), 0.0, 1.0), j = y - f * clamp(dot(y, f) / dot(f, f), 0.0, 1.0), k = z - g * clamp(dot(z, g) / dot(g, g), 0.0, 1.0);
            vec2 d = min(min(vec2(dot(i, i), s * (x.x * e.y - x.y * e.x)), vec2(dot(j, j), s * (y.x * f.y - y.y * f.x))), vec2(dot(k, k), s * (z.x * g.y - z.y * g.x))); return -sqrt(d.x) * sign(d.y); }
        float oval(vec2 p, vec2 r) { float k = length(p / r); return k * (k - 1.0) / max(length(p / (r * r)), 1e-4); }
        vec2 rot(vec2 p, float t) { float c = cos(t), s = sin(t); return vec2(c * p.x + s * p.y, c * p.y - s * p.x); }
        void add(float d) { a = max(a, smoothstep(0.012, -0.012, d)); } void cut(float d) { a *= 1.0 - smoothstep(0.012, -0.012, d); }
        void auto_(vec2 p) { // a car from the side
            add(box(p - vec2(0, -0.10), vec2(0.80, 0.17), 0.10)); add(max(tri(p, vec2(-0.62, 0.0), vec2(0.0, 0.95), vec2(0.66, 0.0)) - 0.02, p.y - 0.36)); cut(max(tri(p, vec2(-0.44, 0.08), vec2(-0.05, 0.72), vec2(-0.05, 0.08)), p.y - 0.25)); cut(max(tri(p, vec2(0.06, 0.08), vec2(0.06, 0.72), vec2(0.47, 0.08)), p.y - 0.25));
            for (int s = -1; s <= 1; s += 2) { vec2 q = p - vec2(0.44 * float(s), -0.27); cut(length(q) - 0.235); add(length(q) - 0.165); } }
        void main() {
            vec2 p = vec2(fragTexCoord.x * 2.0 - 1.0, 1.0 - fragTexCoord.y * 2.0) * 1.06;
            if (kind == 0) { // machine gun on its tripod
                vec2 q = p - vec2(0.0, 0.18); add(box(q - vec2(-0.28, 0.14), vec2(0.38, 0.19), 0.05)); add(box(q - vec2(0.36, 0.19), vec2(0.30, 0.115), 0.03)); add(box(q - vec2(0.80, 0.19), vec2(0.18, 0.05), 0.01)); add(box(q - vec2(0.93, 0.19), vec2(0.06, 0.085), 0.02));
                for (int i = 0; i < 3; i++) cut(box(q - vec2(0.24 + 0.15 * float(i), 0.19), vec2(0.035, 0.055), 0.03)); add(box(q - vec2(-0.76, 0.18), vec2(0.12, 0.045), 0.01)); add(box(q - vec2(-0.88, 0.09), vec2(0.06, 0.19), 0.04)); add(box(q - vec2(-0.20, 0.40), vec2(0.20, 0.035), 0.02));
                add(box(q - vec2(-0.43, -0.25), vec2(0.17, 0.15), 0.03)); add(seg(q, vec2(-0.10, -0.12), vec2(-0.56, -0.98), 0.055)); add(seg(q, vec2(-0.10, -0.12), vec2(0.40, -0.98), 0.055)); cut(box(q - vec2(-0.40, -0.075), vec2(0.20, 0.025), 0.0)); add(length(q - vec2(-0.10, -0.10)) - 0.10); }
            else if (kind == 1) { // mine: a flat round body with its pressure plate
                add(max(box(p - vec2(0, -0.26), vec2(0.90, 0.20), 0.14), -1.0)); add(oval(p - vec2(0, -0.08), vec2(0.90, 0.30))); cut(oval(p - vec2(0, 0.055), vec2(0.66, 0.235))); add(oval(p - vec2(0, 0.10), vec2(0.58, 0.20))); add(box(p - vec2(0, 0.24), vec2(0.20, 0.13), 0.04)); add(oval(p - vec2(0, 0.37), vec2(0.20, 0.07)));
                for (int i = -1; i <= 1; i++) cut(box(p - vec2(0.42 * float(i), -0.34 + 0.05 * abs(float(i))), vec2(0.10, 0.035), 0.03)); }
            else if (kind == 2) { // nitro bottle
                vec2 q = rot(p, -0.32); add(box(q - vec2(0, -0.20), vec2(0.36, 0.68), 0.24)); add(box(q - vec2(0, 0.56), vec2(0.13, 0.12), 0.02)); add(box(q - vec2(0.08, 0.74), vec2(0.26, 0.08), 0.03)); cut(box(q - vec2(0, 0.50), vec2(0.40, 0.022), 0.0));
                cut(min(tri(q, vec2(0.10, 0.20), vec2(-0.22, -0.26), vec2(0.06, -0.20)), tri(q, vec2(-0.10, -0.58), vec2(0.22, -0.12), vec2(-0.06, -0.18)))); }
            else if (kind == 3) { // spanner
                vec2 q = rot(p, 0.785); add(box(q, vec2(0.155, 0.66), 0.0)); add(length(q - vec2(0, 0.66)) - 0.35); add(length(q - vec2(0, -0.68)) - 0.29); cut(box(q - vec2(0, 0.92), vec2(0.145, 0.30), 0.05)); cut(length(q - vec2(0, -0.68)) - 0.125); }
            else if (kind == 4) { // rocket
                vec2 q = rot(p - vec2(0.06, 0.06), -0.785); add(max(max(length(q - vec2(-0.55, 0.16)) - 0.80, length(q - vec2(0.55, 0.16)) - 0.80), 0.16 - q.y)); add(box(q - vec2(0, -0.14), vec2(0.25, 0.44), 0.0)); cut(box(q - vec2(0, 0.27), vec2(0.40, 0.028), 0.0));
                for (int s = -1; s <= 1; s += 2) { vec2 f = vec2(q.x * float(s), q.y); add(tri(f, vec2(0.29, -0.10), vec2(0.29, -0.52), vec2(0.58, -0.66))); } cut(box(q - vec2(0, -0.54), vec2(0.30, 0.03), 0.0)); add(tri(q, vec2(-0.17, -0.60), vec2(0.17, -0.60), vec2(0.0, -1.06))); }
            else if (kind == 5) { add(abs(length(p) - 0.88) - 0.055); auto_(p * 1.24 - vec2(0, -0.10)); } // a bubble around the car
            else if (kind == 6) { // spike strip
                add(box(p - vec2(0, -0.44), vec2(0.94, 0.12), 0.04)); for (int i = 0; i < 5; i++) { float x = -0.74 + 0.37 * float(i); add(tri(p, vec2(x - 0.145, -0.26), vec2(x + 0.145, -0.26), vec2(x, 0.56))); } }
            else if (kind == 7) { // wheel from the front with a long blade on its hub
                add(box(p - vec2(-0.56, 0), vec2(0.27, 0.84), 0.12)); for (int i = -3; i <= 3; i++) cut(seg(p, vec2(-0.86, 0.24 * float(i) + 0.06), vec2(-0.62, 0.24 * float(i) - 0.06), 0.026)); add(box(p - vec2(-0.12, 0), vec2(0.10, 0.34), 0.03)); add(tri(p, vec2(0.05, 0.25), vec2(0.05, -0.25), vec2(1.0, 0.0))); cut(seg(p, vec2(0.24, 0.30), vec2(0.34, -0.30), 0.024)); cut(seg(p, vec2(0.48, 0.30), vec2(0.58, -0.30), 0.024)); }
            else if (kind == 8) { // drop of oil over a puddle
                vec2 q = p - vec2(0, 0.02); add(length(q) - 0.36); add(tri(q, vec2(-0.325, 0.155), vec2(0.325, 0.155), vec2(0.0, 0.90))); cut(max(abs(length(q - vec2(0.0, 0.0)) - 0.225) - 0.03, max(q.x + 0.04, q.y - 0.02))); float w = oval(p - vec2(0, -0.66), vec2(0.90, 0.24)); cut(oval(p - vec2(0, -0.66), vec2(0.98, 0.33))); add(w); }
            else if (kind == 9) { // car of metal with a gleam
                auto_((p - vec2(-0.04, -0.20)) * 0.94); for (int i = 0; i < 2; i++) { vec2 q = abs(p - (i == 0 ? vec2(0.66, 0.58) : vec2(-0.64, 0.50))) / (i == 0 ? 0.34 : 0.22); add((sqrt(q.x) + sqrt(q.y) - 1.0) * 0.12); } }
            else if (kind == 10) { // a car in the air over the waves it makes
                auto_((p - vec2(0, 0.40)) * 1.18); for (int i = 0; i < 3; i++) { vec2 r = vec2(0.34 + 0.29 * float(i), 0.13 + 0.115 * float(i)); vec2 q = p - vec2(0, -0.50); add(max(abs(oval(q, r)) - 0.040, q.y - 0.02)); } }
            else { // a car with arrows that pull it apart
                auto_((p - vec2(0, 0.05)) * 1.28); for (int s = -1; s <= 1; s += 2) for (int t = -1; t <= 1; t += 2) { vec2 q = p * vec2(float(s), float(t)); add(tri(q, vec2(0.96, 0.96), vec2(0.50, 0.96), vec2(0.96, 0.50))); add(seg(q, vec2(0.56, 0.56), vec2(0.80, 0.80), 0.075)); } }
            o = vec4(1.0, 1.0, 1.0, a);
        }
        """;
    // kind 2: item box, kind 3: fireball
    public const string FxMesh = "#version 330\n" + Noise + """
        in vec3 pos; in vec3 nor; in vec3 lp; out vec4 o;
        uniform vec4 colDiffuse; uniform vec3 eye; uniform float time; uniform float age; uniform int kind; uniform float glowPass;
        void main() {
            vec3 n = normalize(nor), v = normalize(eye - pos);
            if (kind == 2) {
                // item box: the same coloured glass as the signs behind the cars, with a bright rim on every side
                vec3 a = abs(lp) * 2.0; vec2 q = a.x > a.y && a.x > a.z ? a.yz : a.y > a.z ? a.xz : a.xy; float d = length(max(q - 0.52, 0.0)) + min(max(q.x - 0.52, q.y - 0.52), 0.0) - 0.30, f = fwidth(d) + 1e-4, face = dot(n, v), fr = pow(1.0 - min(abs(face), 1.0), 3.0);
                float rim = smoothstep(0.050 + f, 0.050, abs(d)), inner = exp(-max(-d, 0.0) * 6.0) * smoothstep(f, -f, d), shine = smoothstep(0.10, 0.0, abs(dot(n, normalize(v + vec3(0.25, 0.85, 0.30))) - 0.93));
                vec3 g = colDiffuse.rgb; if (glowPass > 0.5) { o = vec4(g * (rim * 0.50 + inner * 0.08), (rim * 0.6 + 0.1) * colDiffuse.a); return; }
                vec3 c = g * (0.42 + 0.35 * inner) + mix(g, vec3(1.0), 0.45) * rim * 0.85 + vec3(0.9) * shine * 0.16 + g * fr * 0.4; float al = clamp(0.44 + 0.24 * inner + 0.60 * rim + 0.35 * fr + 0.12 * shine, 0.0, 1.0); if (face < 0.0) al *= 0.28;
                o = vec4(c, al * colDiffuse.a); return;
            }
            if (kind == 4) { // shield bubble: clear glass with a bright rim, a fine honeycomb and a ripple where it was hit
                float fr = pow(1 - abs(dot(n, v)), 2.2); vec2 q = vec2(atan(lp.z, lp.x) * 2.546479, lp.y * 3.0), s = vec2(1.0, 1.7320508); vec2 a = mod(q, s) - s * 0.5, b = mod(q + s * 0.5, s) - s * 0.5; vec2 g = dot(a, a) < dot(b, b) ? a : b; g = abs(g);
                float hex = smoothstep(0.43, 0.49, max(g.x, dot(g, vec2(0.5, 0.8660254)))) * (1 - smoothstep(0.75, 0.95, lp.y)), foot = smoothstep(0.10, 0.0, lp.y); vec3 c = vec3(0.41, 0.82, 1.0); float k = fr * 0.75 + hex * (0.10 + 0.5 * age + 0.25 * fr) + foot * 0.5 + age * 0.3 + 0.03;
                o = vec4(c * k * (glowPass > 0.5 ? 0.45 : 1.0) * colDiffuse.a, 1); return; }
            o = vec4(0);
        }
        """;
    public const string BatchVs = """
        #version 330
        in vec3 vertexPosition; in vec2 vertexTexCoord; in vec4 vertexColor; uniform mat4 mvp; out vec2 uv; out vec4 col;
        void main() { uv = vertexTexCoord; col = vertexColor; gl_Position = mvp * vec4(vertexPosition, 1); }
        """;
    // kind 0: soft spark, 1: jet flame, 2: shockwave ring, 3: light ribbon
    public const string FxBatch = "#version 330\n" + Noise + """
        in vec2 uv; in vec4 col; out vec4 o; uniform int kind; uniform float time;
        void main() {
            vec2 p = uv * 2 - 1; float a = 0, hot = 0;
            if (kind == 0) { float d = length(p); a = pow(max(0, 1 - d), 1.8); hot = smoothstep(0.45, 1, a); }
            else if (kind == 1) {
                float x = uv.x, n = fbm(vec3(x * 3.5 - time * 11, p.y * 1.8, time * 2)), w = pow(1 - x, 0.75) * (0.45 + 0.75 * n) * smoothstep(-0.05, 0.12, x);
                a = smoothstep(w, w * 0.25, abs(p.y)) * smoothstep(1, 0.55, x); hot = smoothstep(w * 0.55, 0, abs(p.y)) * (1 - x * 1.15);
            }
            else if (kind == 2) { float d = length(p), w = fwidth(d); a = smoothstep(0.05 + w, 0.0, abs(d - 0.9)) + 0.22 * smoothstep(0.35, 0.9, d) * step(d, 0.9); hot = smoothstep(0.02 + w, 0.0, abs(d - 0.9)) * 0.6; } // a thin sharp wave with a soft inside
            else if (kind == 11) { // a flying spark or a tracer: a needle with a bright point in front and a fine tail
                float x = uv.x, w = mix(0.03, 0.30, pow(x, 1.6)) * smoothstep(1.0, 0.90, x), f = fwidth(p.y) * 0.9 + 1e-4, core = smoothstep(w + f, w - f, abs(p.y)) * smoothstep(0.0, 0.45, x); a = core + 0.16 * pow(max(0.0, 1.0 - abs(p.y)), 2.5) * x * smoothstep(1.0, 0.8, x); hot = core * smoothstep(0.45, 0.95, x) * 0.85; }
            else if (kind == 4) { // smoke and fire: one soft lit cloud; the whole part of uv holds its shape, how far it has thinned out and how hot it still is
                vec2 id = floor(uv); p = ((uv - id) - 0.05) / 0.9 * 2 - 1; float r = length(p), heat = floor(id.y / 16.0) / 15.0, thin = mod(id.y, 16.0) / 15.0; vec3 q = vec3(p * 1.25 + id.x * 5.3, time * 0.5 + id.x); vec2 bend = vec2(fbm(q + 3.0), fbm(q + 11.0)) - 0.5; q.xy += bend * 1.5; float n = fbm(q), m = fbm(q * 2.6 + 7.0), fine = noise(q * 11.0), n2 = fbm(q + vec3(0.10, 0.22, 0)), body = r + (n - 0.5) * 1.15 + (m - 0.5) * 0.55 + (fine - 0.5) * 0.10 + thin * 0.45; float edge = mix(0.10, 0.34, max(thin, 1.0 - step(0.01, heat)));
                a = smoothstep(0.74 + edge * 0.5, 0.74 - edge, body) * smoothstep(1.0, 0.82, r); float lit = clamp(0.58 + 0.36 * p.y + (n - n2) * 3.4 + (m - 0.5) * 0.35, 0.18, 1.3); vec3 c = col.rgb * lit;
                if (heat > 0.0) { float t = heat * (1.22 - r * 0.62) + (n - 0.5) * 1.25 + (m - 0.5) * 0.80 + 0.04 + 0.26 * smoothstep(0.78, 1.0, heat); vec3 f = mix(vec3(0.50, 0.07, 0.012), vec3(1.25, 0.36, 0.05), smoothstep(0.12, 0.36, t)); f = mix(f, vec3(1.80, 0.98, 0.26), smoothstep(0.32, 0.58, t)); f = mix(f, vec3(2.0, 1.55, 0.85), smoothstep(0.66, 1.0, t)); c = mix(c * 0.8, f, smoothstep(0.08, 0.28, t)); } o = vec4(c, clamp(a, 0, 1) * col.a); return; }
            else if (kind == 9) { // what a car keeps the light away from: darkest right below, soft around it. Works without any sun
                vec2 q = abs(p * vec2(3.3, 2.1)) - vec2(1.75, 0.62); float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0), k = smoothstep(1.35, -0.30, d); o = vec4(0.008, 0.009, 0.014, (0.35 * k + 0.60 * k * k * k) * col.a); return; }
            else if (kind == 10) { float r = length(p); o = vec4(col.rgb, smoothstep(1.0, 0.0, r) * smoothstep(1.0, 0.0, r) * col.a); return; } // plain soft light on the ground
            else if (kind == 8) { float r = length(p), n = fbm(vec3(p * 2.2, col.r * 40.0)); o = vec4(0.012, 0.011, 0.012, smoothstep(1.0, 0.15, r + (n - 0.5) * 0.9) * col.a); return; } // soot on the road
            else if (kind == 5) { // slipstream on the road: two hairlines and short strokes of air flowing towards the car ahead. uv.x is in metres
                float fy = fwidth(p.y) + 1e-4, e = 1 - smoothstep(0.03, 0.03 + fy * 1.5, abs(abs(p.y) - 0.90)); a = e * 0.55; for (int i = -1; i <= 1; i++) { float q = fract(uv.x / 13.0 - time * 3.1 + float(i) * 0.37), s = smoothstep(0.35, 0.95, q) * (1 - smoothstep(0.95, 1.0, q)); a = max(a, s * (1 - smoothstep(0.045, 0.045 + fy * 2.0, abs(p.y - float(i) * 0.48)))); } a += 0.07 * (1 - abs(p.y)); hot = 0.25; }
            else if (kind == 7) { float y = uv.y, half1 = mix(0.07, 0.95, y); a = smoothstep(half1, half1 * 0.15, abs(p.x)) * pow(1.0 - y, 1.6) * smoothstep(0.0, 0.04, y); } // the cone of light under a street lamp
            else if (kind == 12) { // flames standing on the road. uv.y runs up, red holds the shape
                float y = uv.y, s = col.r * 41.0, n = fbm(vec3(p.x * 1.5 + s, y * 2.1 - time * 2.4, time * 0.8 + s)), m = fbm(vec3(p.x * 4.0 - s, y * 4.5 - time * 4.2, s)), x = p.x + (n - 0.5) * 1.1 * y, t = 1.02 - y * 1.05 - x * x * (1.15 + 1.9 * y) + (n - 0.5) * 1.15 + (m - 0.5) * 0.65;
                vec3 c = mix(vec3(0.55, 0.07, 0.01), vec3(1.2, 0.34, 0.04), smoothstep(0.10, 0.40, t)); c = mix(c, vec3(1.5, 0.82, 0.22), smoothstep(0.45, 0.80, t)); c = mix(c, vec3(1.6, 1.3, 0.75), smoothstep(0.85, 1.15, t)); o = vec4(c, smoothstep(0.06, 0.34, t) * smoothstep(0.0, 0.10, y) * smoothstep(1.0, 0.82, y) * smoothstep(1.0, 0.8, abs(p.x)) * col.a); return; }
            else if (kind == 6) { a = smoothstep(1.0, 0.35, abs(p.y)); } // a plain thin line
            else { a = pow(max(0, 1 - abs(p.y)), 1.4); hot = smoothstep(0.6, 1, a) * 0.6; }
            o = vec4(mix(col.rgb, vec3(1), clamp(hot, 0, 1)), clamp(a, 0, 1) * col.a);
        }
        """;
    // Where corners and the ground under things get less light from the sky. Works from the depth of the finished picture.
    const string DepthFn = """
        #version 330
        out vec4 o; uniform vec2 size; uniform vec2 view; uniform sampler2D depthMap; uniform sampler2D map;
        float far(vec2 u) { return 800.0 / (1600.25 - (texture(depthMap, u).r * 2.0 - 1.0) * 1599.75); }
        vec3 at(vec2 u) { float z = far(u); return vec3((u * 2.0 - 1.0) * view * z, -z); }
        """;
    public const string Corners = DepthFn + """

        void main() {
            vec2 u = gl_FragCoord.xy / size, t = 1.0 / size; vec3 p = at(u); float z = -p.z; if (z > 260.0) { o = vec4(1); return; }
            vec3 a = at(u + vec2(t.x, 0)) - p, b = p - at(u - vec2(t.x, 0)), c = at(u + vec2(0, t.y)) - p, d = p - at(u - vec2(0, t.y)); vec3 n = normalize(cross(abs(a.z) < abs(b.z) ? a : b, abs(c.z) < abs(d.z) ? c : d));
            float turn = 6.2832 * fract(52.9829189 * fract(dot(floor(gl_FragCoord.xy), vec2(0.06711056, 0.00583715)))), s = 0.0; 
            for (int i = 0; i < 16; i++) { float k = (float(i) + 0.5) / 16.0, r = mix(0.25, 2.2, k * k), w = turn + float(i) * 2.39996; vec2 q = u + vec2(cos(w), sin(w)) * min(vec2(r) / (view * z * 2.0), vec2(0.16)); if (q.x < 0.0 || q.y < 0.0 || q.x > 1.0 || q.y > 1.0) continue; vec3 v = at(q) - p; float l = dot(v, v); s += max(dot(v, n) - 0.02 - z * 0.0016, 0.0) / (sqrt(l) + 0.05) * smoothstep(3.2, 0.6, sqrt(l)); }
            float ao = clamp(1.0 - s / 16.0 * 2.3, 0.0, 1.0); o = vec4(vec3(mix(ao, 1.0, smoothstep(120.0, 260.0, z))), 1);
        }
        """;
    public const string Soften = DepthFn + """

        uniform vec2 dir;
        void main() { vec2 u = gl_FragCoord.xy / size, t = dir / size; float z = far(u), s = 0.0, w = 0.0; for (int i = -4; i <= 4; i++) { vec2 q = u + t * float(i); float k = exp(-float(i * i) * 0.09) * max(0.001, 1.0 - abs(far(q) - z) / (0.25 + z * 0.03)); s += texture(map, q).r * k; w += k; } o = vec4(vec3(s / w), 1); }
        """;
    // Puts it together: corners darkened a little warm, bright parts rolled off instead of cut off, a hint of richer colour.
    public const string Finish = DepthFn + """

        uniform sampler2D scene; uniform vec3 move; uniform vec3 carAt; uniform vec3 carX; uniform vec3 carY; uniform vec3 carZ; uniform vec3 carSize; uniform vec4 others[8]; uniform float city; uniform vec4 shock; uniform vec3 calm;
        vec3 pick(vec2 u) { vec3 c = max(texture(scene, u).rgb, 0.0); float ao = texture(map, u).r, l = max(c.r, max(c.g, c.b)); return c * mix(vec3(1), mix(vec3(0.30, 0.28, 0.33), vec3(1), ao), 1.0 - smoothstep(0.95, 1.4, l)); }
        bool own(vec3 p) { p -= carAt; vec3 q = abs(vec3(dot(p, carX), dot(p, carY), dot(p, carZ))); return all(lessThan(q, carSize)); }
        void main() { vec2 u = gl_FragCoord.xy / size; if (shock.w > 0.001) { vec2 as = vec2(size.x / size.y, 1.0), d = (u - shock.xy) * as; float r = length(d); u -= d / max(r, 1e-3) / as * shock.w * exp(-pow((r - shock.z) / (0.03 + shock.z * 0.16), 2.0)); } vec3 c = pick(u); float l;
            // Speed blur: how far this spot really moved across the screen during the last moment. The far distance and the cars stay sharp.
            if (dot(move, move) > 1e-5) { vec3 p = at(u); if (!own(p)) { vec3 was = p + move; vec2 d = was.xy / (max(-was.z, 0.5) * view) * 0.5 + 0.5 - u; for (int i = 0; i < 8; i++) if (others[i].w > 0.5) d *= smoothstep(2.3, 3.4, distance(p, others[i].xyz) / others[i].w); if (calm.z > 0.0) d *= mix(0.12, 1.0, smoothstep(calm.z * 0.55, calm.z * 1.25, length((u - calm.xy) * vec2(size.x / size.y, 1.0)))); /* an explosion stays sharp while the world rushes by */ float far1 = length(d * vec2(size.x / size.y, 1.0)); d *= min(1.0, 0.085 / max(far1, 1e-5));
                    if (far1 > 0.0012) { float w = 1.0, jit = fract(52.9829189 * fract(dot(floor(gl_FragCoord.xy), vec2(0.06711056, 0.00583715)))); for (int i = 0; i < 14; i++) { vec2 q = u + d * ((float(i) + jit) / 14.0 - 0.35); if (q.x < 0.0 || q.y < 0.0 || q.x > 1.0 || q.y > 1.0 || own(at(q))) continue; c += pick(q); w += 1.0; } c /= w; } } }
            l = max(c.r, max(c.g, c.b)); if (l > 0.68) { float k = 0.68 + 0.32 * (1.0 - exp(-(l - 0.68) / 0.42)); c = mix(c * (k / l), vec3(k), 0.22 * smoothstep(0.9, 2.2, l)); }
            float g = dot(c, vec3(0.3, 0.59, 0.11)); c = mix(vec3(g), c, 1.06); c = mix(c, c * c * (3.0 - 2.0 * c), 0.22 + 0.16 * city); c += city * (vec3(-0.010, 0.004, 0.020) * (1.0 - smoothstep(0.0, 0.45, g)) + vec3(0.022, 0.006, -0.018) * smoothstep(0.35, 0.9, g)); vec2 vg = (u - 0.5) * vec2(1.05, 0.95); c *= 1.0 - (0.34 + 0.22 * city) * smoothstep(0.16, 0.56, dot(vg, vg) * 1.25);
            // A very fine dot screen in the shade only, like good print. Felt more than seen.
            float cell = max(3.0, size.y / 190.0), dark = 1.0 - smoothstep(0.10, 0.50, g); vec2 k2 = mat2(0.7071, -0.7071, 0.7071, 0.7071) * gl_FragCoord.xy / cell; float r2 = 0.46 * sqrt(dark), soft2 = 0.8 / cell, dot2 = smoothstep(r2 + soft2, r2 - soft2, length(fract(k2) - 0.5)); c *= 1.0 - 0.065 * dot2 * dark;
            o = vec4(c, 1); }
        """;
    // Bright plates with dark writing on them: they neither shine in white nor get any light on top.
    const string Plates = """
        uniform vec4 plates[48]; uniform int plateCount; uniform vec2 size;
        float plate(vec2 uv) { vec2 p = vec2(uv.x, 1 - uv.y) * size; for (int i = 0; i < plateCount; i++) { vec4 q = plates[i]; vec2 d = abs(p - q.xy); if (q.w < 0 ? length(d) < q.z : d.x < q.z && d.y < q.w) return 1; } return 0; }
        float top(vec3 c) { return max(c.r, max(c.g, c.b)); }

        """;
    // What the instruments added to the picture, as a light source: mostly the colours, white only a touch. Plus the very brightest spots of the world.
    public const string Lift = "#version 330\n" + Plates + """
        in vec2 fragTexCoord; out vec4 o; uniform sampler2D texture0; uniform sampler2D under; uniform float world;
        void main() { vec3 b = texture(texture0, fragTexCoord).rgb, a = texture(under, fragTexCoord).rgb; float m = top(b), low = min(b.r, min(b.g, b.b)), colour = smoothstep(0.2, 0.6, (m - low) / max(m, 0.01));
            float ui = smoothstep(0.10, 0.45, top(abs(b - a))) * smoothstep(0.45, 0.85, m); vec3 c = b * ui * mix(0.24 * (1 - plate(fragTexCoord)), 1.15, colour);
            c += a * smoothstep(0.90, 1.0, top(a)) * (1 - ui) * 0.10 * world; o = vec4(c, 1); }
        """;
    // Puts the halo around the instruments but not on top of them, so letters keep their colour.
    public const string Halo = "#version 330\n" + Plates + """
        in vec2 fragTexCoord; in vec4 fragColor; out vec4 o; uniform sampler2D texture0; uniform sampler2D under; uniform sampler2D over;
        void main() { float m = smoothstep(0.06, 0.35, top(abs(texture(over, fragTexCoord).rgb - texture(under, fragTexCoord).rgb))); m = max(m, plate(fragTexCoord)); o = vec4(texture(texture0, fragTexCoord).rgb * fragColor.rgb * (1 - m), 1); }
        """;
    public const string Blur = """
        #version 330
        in vec2 fragTexCoord; out vec4 o; uniform sampler2D texture0; uniform vec2 dir;
        void main() { vec3 c = texture(texture0, fragTexCoord).rgb * 0.227; float w[4] = float[](0.1946, 0.1216, 0.0540, 0.0162);
            for (int i = 0; i < 4; i++) { vec2 d = dir * (i + 1); c += (texture(texture0, fragTexCoord + d).rgb + texture(texture0, fragTexCoord - d).rgb) * w[i]; } o = vec4(c, 1); }
        """;
    // Streaks at the edge of the screen while boosting.
    public const string Speed = "#version 330\n" + Noise + """
        in vec2 fragTexCoord; out vec4 o; uniform float time; uniform float amount;
        void main() { vec2 p = fragTexCoord * 2 - 1; float r = length(p), a = atan(p.y, p.x);
            float n = noise(vec3(a * 26, r * 1.4 - time * 9, 3)); float s = smoothstep(0.66, 0.95, n) * smoothstep(0.62, 1.25, r);
            o = vec4(mix(vec3(0.45, 0.8, 1), vec3(1), s), s * amount * 0.5); }
        """;
    public const string Dots = """
        #version 330
        in vec4 fragColor; out vec4 o; uniform vec2 size; void main() { vec2 c = gl_FragCoord.xy, q = mat2(0.707, -0.707, 0.707, 0.707) * c / (size.y / 52.0); float g = clamp(1.05 - c.y / size.y * 1.15 + 0.35 * (c.x / size.x - 0.5), 0.0, 1.0), d = length(fract(q) - 0.5), r = g * 0.62;
            o = vec4(fragColor.rgb, (1.0 - smoothstep(r - 0.05, r + 0.05, d)) * step(0.02, g)); }
        """;
    /// <summary>The studio behind the menu: two coloured lights on a dark wall, soft beams from above and their shine on the floor.</summary>
    public const string Stage = """
        #version 330
        out vec4 o; uniform vec2 size; uniform float time; uniform vec3 a; uniform vec3 b;
        float h(vec2 p) { return fract(52.9829189 * fract(dot(floor(p), vec2(0.06711056, 0.00583715)))); }
        float pool(vec2 p, vec2 c, vec2 r) { vec2 q = (p - c) / r; return exp(-dot(q, q)); }
        void main() { vec2 u = gl_FragCoord.xy / size, p = vec2((u.x - 0.5) * size.x / size.y, u.y); float s = sin(time * 0.23) * 0.06, t = cos(time * 0.17) * 0.05, H = 0.585;
            vec3 c = mix(vec3(0.020, 0.021, 0.036), vec3(0.030, 0.032, 0.054), u.y); float wall = smoothstep(H - 0.16, H + 0.10, u.y);
            c += wall * (a * pool(p, vec2(0.52 + s, 0.70), vec2(0.62, 0.34)) * 0.42 + b * pool(p, vec2(-0.55 + t, 0.78), vec2(0.66, 0.36)) * 0.36);
            for (int i = 0; i < 4; i++) { float k = float(i), x = -0.75 + k * 0.5 + 0.05 * sin(time * 0.2 + k * 2.0), d = p.x - x - (1.08 - p.y) * (0.20 * sin(time * 0.13 + k * 1.7)), w = 0.035 + (1.08 - p.y) * 0.17; c += mix(b, a, k / 3.0) * exp(-d * d / (w * w)) * 0.10 * smoothstep(0.35, 1.0, p.y); }
            c += (1.0 - wall) * (a * pool(p, vec2(0.45 + s, 0.50), vec2(0.60, 0.20)) * 0.55 + b * pool(p, vec2(-0.50 + t, 0.46), vec2(0.60, 0.18)) * 0.40);
            c *= 1.0 - 0.45 * smoothstep(0.35, 1.05, length((u - 0.5) * vec2(1.1, 1.0)) * 1.3); o = vec4(c + (h(gl_FragCoord.xy) - 0.5) / 255.0, 1); }
        """;
    /// <summary>A card of dark glass with a coloured rim. lit 1: it glows in its colour. solid 1: it is filled with it.</summary>
    public const string Card = """
        #version 330
        out vec4 o; uniform vec2 mid; uniform vec2 dim; uniform vec3 tint; uniform float lit; uniform float solid; uniform float k; uniform float round; uniform float fade;
        void main() { vec2 p = gl_FragCoord.xy - mid, q = abs(p) - dim + round; float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - round, in1 = smoothstep(0.6, -0.6, d), y = p.y / dim.y * 0.5 + 0.5, x = p.x / dim.x * 0.5 + 0.5;
            vec3 c = mix(vec3(0.040, 0.044, 0.068), tint, 0.045 + 0.030 * y + lit * (0.10 + 0.20 * y + 0.12 * (1.0 - x))); c += tint * exp(d / (11.0 * k)) * 0.24 * lit; c = mix(c, mix(tint * 0.80, mix(tint, vec3(1), 0.18), y), solid);
            float rim = smoothstep(1.5 * k, 0.3 * k, abs(d + 1.0 * k)) * max(lit, solid); c = mix(c, mix(tint, vec3(1), 0.30 * max(lit, solid)), rim);
            float halo = exp(-max(d, 0.0) / (7.0 * k)) * smoothstep(26.0 * k, 8.0 * k, d) * 0.42 * lit, al = mix(0.88, 0.92, lit); al = mix(mix(al, 1.0, solid), 1.0, rim * 0.6) * in1; float all = max(al, halo * (1.0 - in1)); o = vec4(mix(tint, c, in1), all * fade); }
        """;
    /// <summary>The oversized menu word and its backdrop: one flat colour with a fine, regular dot screen punched in.</summary>
    public const string WordDots = """
        #version 330
        in vec2 fragTexCoord; in vec4 fragColor; out vec4 o; uniform sampler2D texture0; uniform float cell; uniform float hole; uniform vec3 a; uniform vec3 b;
        void main() { vec2 q = fract(gl_FragCoord.xy / cell) - 0.5; float u = fragTexCoord.x, v = fragTexCoord.y; float d = smoothstep(0.20 - 0.9 / cell, 0.20 + 0.9 / cell, length(q)); vec3 c = mix(mix(b, a, smoothstep(0.1, 0.9, u)), vec3(1), 0.34 + 0.30 * v); o = vec4(c, texture(texture0, fragTexCoord).a * fragColor.a * mix(hole, 1.0, d) * mix(0.30, 1.0, smoothstep(0.05, 0.75, v))); }
        """;
    public const string TextFill = """
        #version 330
        in vec2 fragTexCoord; in vec4 fragColor; out vec4 o; uniform sampler2D texture0; uniform vec3 top; uniform vec3 bot; uniform vec2 span;
        void main() {
            float h = span.y - span.x, t = clamp((gl_FragCoord.y - span.x) / h, 0.0, 1.0), cell = max(4.0, h * 0.105); vec2 q = mat2(0.7071, 0.7071, -0.7071, 0.7071) * gl_FragCoord.xy / cell; float r = 0.68 * (1.0 - smoothstep(0.02, 0.66, t)), aa = 0.75 / cell;
            vec3 c = mix(top, bot, h > 20.0 ? (1.0 - smoothstep(r - aa, r + aa, length(fract(q) - 0.5))) * step(0.04, r) : 1.0 - smoothstep(0.15, 0.8, t));
            o = vec4(c, texture(texture0, fragTexCoord).a * fragColor.a); }
        """;
}
