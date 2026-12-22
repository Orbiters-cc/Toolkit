// The photoshoot's effects over a rendered shot. Sizes are fractions of the image (or scale with its height), so the small
// live preview looks like the full-size capture. Passes: 0 ambient occlusion, 1 occlusion applied, 2 depth of field,
// 3-5 bloom (threshold, down, up), 6 the rest in one go (lens distortion, chromatic aberration, bloom, comic halftone,
// vignette, grain), 7-11 Ink bleed and Pencil (PhotoshootSketch.cs: the grey pushed about or not, softened, drawn), 12-19
// what the depth of field puts together in 2 (how blurred, behind and before it apart, how far, each through the lens).
Shader "Hidden/Orbiters/PhotoshootEffects"
{
    Properties
    {
        _MainTex ("", 2D) = "white" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _DepthNormals;
    sampler2D _AoTex;
    float4 _AoTex_TexelSize;
    sampler2D _BloomTex;
    float _HasDepth;
    float4 _Frustum;  // x: tan(half vertical fov) * aspect, y: tan(half vertical fov)
    float4 _Screen;   // destination: width, height, 1 / width, 1 / height
    float4 _Ao;       // strength, radius (m), bias (m)
    float4 _Bloom;    // threshold, knee, intensity
    float4 _Lens;     // distortion, chromatic aberration, vignette, grain
    float4 _Halftone; // on (1) or off, dot cell (px), outline width (px), grain seed
    float4 _Comic;    // tones, dots on (1) or off
    float _Focus;     // distance of the avatar's view point (m)
    // Ink bleed: how far the ink is pushed (px), the scale (px per pixel of the 720-high reference), the threshold, the
    // grain. Pencil: the hatching, the outline, the darkness, the scale.
    float4 _Sketch;
    float _SketchSamples; // sub-points a side for the ink, the fibres and the hatching (PhotoshootSketch.SubSamples)
    float4 _SketchOutline; // the pencil outline's taps apart (px) and gain (PhotoshootSketch.OutlineTaps)
    float4 _Soften;   // a blur's reach (px), its direction (x, y)
    float _Kernel[32];
    float4 _InkColor, _PaperColor; // encoded sRGB
    sampler2D _Turbulence;  // PhotoshootSketch.Tables: 514 wide, 9 rows a seed
    sampler2D _SketchTex;   // the grey (premultiplied as grey, alpha), softened
    float4 _SketchTex_TexelSize;

    struct v2f
    {
        float4 pos : SV_POSITION;
        float2 uv : TEXCOORD0;
    };

    v2f vert(appdata_img v)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord;
        return o;
    }

    float4 DepthNormal(float2 uv) { return tex2Dlod(_DepthNormals, float4(uv, 0, 0)); }

    // Nothing drawn there (cleared to 0): far away.
    float Depth(float2 uv)
    {
        float d = DepthNormal(uv).w;
        return d > 0 ? d : 1e4;
    }

    // View space with +z away from the camera, in metres.
    float3 ViewPosition(float2 uv, float depth) { return float3((uv * 2 - 1) * _Frustum.xy * depth, depth); }

    float Hash(float2 p)
    {
        p = frac(p * float2(123.34, 456.21));
        p += dot(p, p + 45.32);
        return frac(p.x * p.y);
    }

    float Luma(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }

    float EncodeSrgb(float v)
    {
        v = saturate(v);
        return v <= 0.0031308 ? v * 12.92 : 1.055 * pow(v, 1.0 / 2.4) - 0.055;
    }

    float DecodeSrgb(float v)
    {
        v = saturate(v);
        return v <= 0.04045 ? v / 12.92 : pow((v + 0.055) / 1.055, 2.4);
    }

    // What the filters see of a colour as stored: encoded values.
    float3 Shown(float3 c)
    {
    #ifdef UNITY_COLORSPACE_GAMMA
        return saturate(c);
    #else
        return float3(EncodeSrgb(c.r), EncodeSrgb(c.g), EncodeSrgb(c.b));
    #endif
    }

    float3 Box4(sampler2D t, float2 uv, float2 texel)
    {
        float4 o = texel.xyxy * float4(-1, -1, 1, 1);
        return (tex2D(t, uv + o.xy).rgb + tex2D(t, uv + o.zy).rgb + tex2D(t, uv + o.xw).rgb + tex2D(t, uv + o.zw).rgb) * 0.25;
    }

    // ---- Ambient occlusion: how much nearby geometry hides each point, from the depth pass ------------------------

    #define AO_SAMPLES 32
    static const float kTurns[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

    // The surface's own direction, read from the depth around it (the nearer neighbour each way, so an edge does not bend it),
    // always towards the camera.
    float3 SurfaceNormal(float2 uv, float3 p)
    {
        float2 t = _Screen.zw;
        float l = Depth(uv - float2(t.x, 0)), r = Depth(uv + float2(t.x, 0));
        float d = Depth(uv - float2(0, t.y)), u = Depth(uv + float2(0, t.y));
        float3 across = abs(r - p.z) < abs(l - p.z) ? ViewPosition(uv + float2(t.x, 0), r) - p : p - ViewPosition(uv - float2(t.x, 0), l);
        float3 up = abs(u - p.z) < abs(d - p.z) ? ViewPosition(uv + float2(0, t.y), u) - p : p - ViewPosition(uv - float2(0, t.y), d);
        float3 n = cross(across, up);
        n /= max(length(n), 1e-12);
        return dot(n, p) > 0 ? -n : n;
    }

    float4 FragOcclusion(v2f i) : SV_Target
    {
        float4 dn = DepthNormal(i.uv);
        if (dn.w <= 0) return 1;
        float3 p = ViewPosition(i.uv, dn.w);
        // The mesh's normal is smoother than its triangles, but some meshes' point into them (mirrored parts, planes whose normals
        // go against their faces): taken as it was, everything around such a point was "inside" the surface and it went black.
        float3 surface = SurfaceNormal(i.uv, p);
        float3 n = float3(dn.x, dn.y, -dn.z);
        if (dot(n, surface) < 0) n = -n;
        n = dot(n, surface) > 0.3 ? normalize(n) : surface;
        float3 up = abs(n.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0);
        float3 tx = normalize(cross(up, n));
        float3 ty = cross(n, tx);
        // One of 16 turns, the same every 4 pixels: the smoothing over 4 x 4 pixels leaves no noise.
        int2 cell = int2(fmod(floor(i.uv * floor(_Screen.xy * 0.5)), 4));
        float spin = kTurns[cell.y * 4 + cell.x] / 16 * 6.2831853;
        float bias = max(_Ao.z, p.z * 0.002);
        float occlusion = 0;
        float seen = 0;
        [unroll]
        for (int k = 0; k < AO_SAMPLES; k++)
        {
            // A cosine-weighted spiral over the hemisphere around the normal, nearer points first.
            float t = (k + 0.5) / AO_SAMPLES;
            float a = spin + k * 2.39996323;
            float r = sqrt(t);
            float3 h = float3(cos(a) * r, sin(a) * r, sqrt(1 - t));
            float3 s = p + (tx * h.x + ty * h.y + n * h.z) * _Ao.y * lerp(0.15, 1, frac(k * 0.61803399 + 0.5));
            float2 suv = s.xy / (s.z * _Frustum.xy) * 0.5 + 0.5;
            // Outside the picture nothing is known.
            float inside = all(suv == saturate(suv)) ? 1.0 : 0.0;
            float sd = Depth(suv);
            // Something far in front only stands before this point: it casts nothing here.
            float near = 1 - smoothstep(0.6, 1.3, abs(p.z - sd) / _Ao.y);
            occlusion += (sd < s.z - bias ? near : 0) * inside;
            seen += inside;
        }
        return 1 - occlusion / max(seen, 1);
    }

    float4 FragApplyOcclusion(v2f i) : SV_Target
    {
        float4 c = tex2D(_MainTex, i.uv);
        float d0 = Depth(i.uv);
        float sum = 0;
        float weights = 0;
        // Smoothed across neighbours at about the same depth, so the noise goes and silhouettes stay sharp.
        [unroll]
        for (int x = -3; x <= 3; x++)
        {
            [unroll]
            for (int y = -3; y <= 3; y++)
            {
                float2 uv = i.uv + float2(x, y) * _AoTex_TexelSize.xy;
                // Every turn of the pattern counts as much as the others in these weights.
                float w = (4 - abs(x)) * (4 - abs(y)) / (1 + abs(Depth(uv) - d0) * 40 / max(d0 * 0.4, 0.2));
                sum += tex2D(_AoTex, uv).r * w;
                weights += w;
            }
        }
        float ao = sum / max(weights, 1e-4);
        c.rgb *= pow(saturate(ao), 3 * _Ao.x);
        return c;
    }

    // ---- Depth of field: a lens of a chosen shape, sharp at its focus --------------------------------------------
    // What is behind the focus and what is before it are blurred apart (half the size, weighted by the layer), so a sharp avatar
    // neither spreads into the background nor takes any of it on; what is before spreads over what is behind. Every pixel
    // reads the same points of the lens in copies as coarse as those points are apart: no noise, and the lens's own shape.

    #define DOF_MOST 256
    float4 _DofLens;   // blur per |1 - focus / depth| (radius, share of the height), the largest radius, before (0-1), behind (0-1)
    float4 _DofFocus;  // focus (m), the sharp band (of |1 - focus / depth|), highlights (0-1), points of the lens used
    float4 _DofTaps[DOF_MOST]; // a point of the lens (y up), its share of the way to the edge, its weight
    sampler2D _DofBlurs;  // behind: share / radius^2 (in its own pixels), share; before: the same
    float4 _DofBlurs_TexelSize;
    sampler2D _DofReach;  // the largest radius around of what is before, the smallest there; the smallest of what is behind
    float4 _DofReach_TexelSize;
    sampler2D _DofBehind, _DofBefore, _DofHidden;

    // Out of focus: positive behind, negative before, as a share of the picture's height.
    float SignedBlur(float depth)
    {
        float off = 1 - _DofFocus.x / depth;
        float radius = min(max(abs(off) - _DofFocus.y, 0) * _DofLens.x, _DofLens.y);
        return off > 0 ? radius * _DofLens.w : -radius * _DofLens.z;
    }

    // The radius (share of the height) from what _DofBlurs holds. Averaged this way in the coarser copies, each light keeps its
    // brightness however far it spreads.
    float Radius(float2 b) { return b.y > 1e-3 ? max(sqrt(b.y / max(b.x, 1e-6)), 0.75) * _DofBlurs_TexelSize.y : 0; }

    // The four pixels under one of half the size.
    float4 FragBlurs(v2f i) : SV_Target
    {
        float4 o = 0;
        [unroll]
        for (int k = 0; k < 4; k++)
        {
            float b = SignedBlur(Depth(i.uv + (float2(k & 1, k >> 1) - 0.5) * _Screen.zw));
            float share = saturate(abs(b) * _Screen.y * 2);
            float pixels = max(abs(b) * _Screen.y * 0.5, 0.75);
            float2 one = float2(share / (pixels * pixels), share);
            o += b > 0 ? float4(one, 0, 0) : float4(0, 0, one);
        }
        return o * 0.25;
    }

    // A light out of focus outweighs what it spreads over, as on film: more than a picture's white says.
    float Highlight(float3 c)
    {
        float over = max(Luma(Shown(c)) - 0.6, 0);
        return 1 + _DofFocus.z * 24 * over * over;
    }

    float4 Layer(float2 uv, float side)
    {
        float4 o = 0;
        [unroll]
        for (int k = 0; k < 4; k++)
        {
            float2 at = uv + (float2(k & 1, k >> 1) - 0.5) * _Screen.zw;
            // The picture is smoothed at edges and the depth is not: the farthest neighbour's colour may be half the avatar's, so
            // a pixel counts as behind only when all around it is.
            float b = SignedBlur(Depth(at));
            if (side > 0)
            {
                b = min(b, min(SignedBlur(Depth(at + float2(_Screen.z, 0))), SignedBlur(Depth(at - float2(_Screen.z, 0)))));
                b = min(b, min(SignedBlur(Depth(at + float2(0, _Screen.w))), SignedBlur(Depth(at - float2(0, _Screen.w)))));
            }
            float share = saturate(b * side * _Screen.y * 2);
            float3 c = tex2Dlod(_MainTex, float4(at, 0, 0)).rgb;
            o += float4(c, 1) * share * Highlight(c);
        }
        return o * 0.25;
    }

    float4 FragBehind(v2f i) : SV_Target { return Layer(i.uv, 1); }
    float4 FragBefore(v2f i) : SV_Target { return Layer(i.uv, -1); }

    // The picture without what is before: what a blurred foreground lets through where it was.
    float4 FragHidden(v2f i) : SV_Target
    {
        float4 o = 0;
        [unroll]
        for (int k = 0; k < 4; k++)
        {
            float2 at = i.uv + (float2(k & 1, k >> 1) - 0.5) * _Screen.zw;
            float b = min(SignedBlur(Depth(at)), 0);
            b = min(b, min(SignedBlur(Depth(at + float2(_Screen.z, 0))), SignedBlur(Depth(at - float2(_Screen.z, 0)))));
            b = min(b, min(SignedBlur(Depth(at + float2(0, _Screen.w))), SignedBlur(Depth(at - float2(0, _Screen.w)))));
            o += float4(tex2Dlod(_MainTex, float4(at, 0, 0)).rgb, 1) * (1 - saturate(-b * _Screen.y * 2));
        }
        return o * 0.25;
    }

    // Taken from ever farther around until something is found.
    float3 Hidden(float2 uv)
    {
        float4 sum = 0;
        [loop]
        for (int k = 1; k < 9; k++)
        {
            float4 c = tex2Dlod(_DofHidden, float4(uv, 0, k));
            sum += c * (1 - saturate(sum.a)) * (k < 3 ? 0.5 : 1);
        }
        return sum.rgb / max(sum.a, 1e-4);
    }

    // The largest and the smallest blur in each block, then among the blocks around.
    float4 FragReach(v2f i) : SV_Target
    {
        float most = 0;
        float2 least = 1;
        [loop]
        for (int x = 0; x < 8; x++)
        {
            [loop]
            for (int y = 0; y < 8; y++)
            {
                float4 b = tex2Dlod(_DofBlurs, float4(i.uv + (float2(x, y) - 3.5) * _DofBlurs_TexelSize.xy, 0, 0));
                float before = Radius(b.ba), behind = Radius(b.rg);
                most = max(most, before);
                least = min(least, float2(before > 0 ? before : 1, behind > 0 ? behind : 1));
            }
        }
        return float4(most, least, 0);
    }

    float4 FragReachAround(v2f i) : SV_Target
    {
        float most = 0;
        float2 least = 1;
        // Blocks as far as the largest blur, and one more.
        int blocks = min((int)ceil(_DofLens.y * max(_DofLens.z, _DofLens.w) * _DofReach_TexelSize.w) + 1, 9);
        [loop]
        for (int x = -blocks; x <= blocks; x++)
        {
            [loop]
            for (int y = -blocks; y <= blocks; y++)
            {
                float4 reach = tex2Dlod(_DofReach, float4(i.uv + float2(x, y) * _DofReach_TexelSize.xy, 0, 0));
                float away = max(max(abs(x), abs(y)) - 1.5, 0) * _DofReach_TexelSize.y;
                most = max(most, reach.r > away ? reach.r : 0);
                least = min(least, away > 0 ? max(reach.gb, away) : reach.gb);
            }
        }
        return float4(most, least, 0);
    }

    // How coarse a copy to read so the lens's points, `radius` (share of the height) wide in all, leave no gap: 2.2 points apart.
    float Coarseness(float radius)
    {
        float apart = 1.7725 * radius * _DofBlurs_TexelSize.w / sqrt(_DofFocus.w);
        return log2(max(apart, 1)) + 0.3 * saturate(apart * 2 - 2);
    }

    float2 Across() { return float2(_Screen.y * _Screen.z, 1); }

    // Whether a point blurred over `reach` spreads as far as `away`: its edge as soft as the lens's points are apart, and never
    // softer than its own blur (a point barely blurred stays where it is).
    float Reaches(float reach, float away, float soft)
    {
        soft = min(soft, max(reach * 0.5, _DofBlurs_TexelSize.y * 0.5));
        return saturate((reach - away) / soft + 0.5);
    }

    // What spreads here, over discs of the lens each three times smaller than the last: a point is taken from the disc near its own
    // blur's size, so what is barely blurred is read as finely beside a wide blur as alone. rgb x weight, weight; and how much
    // of the picture they hide.
    float4 Gather(float2 at, float radius, float least, float most, bool before, out float cover)
    {
        float4 sum = 0;
        cover = 0;
        int points = (int)_DofFocus.w;
        float size = radius;
        [loop]
        for (int scale = 0; scale < 4; scale++)
        {
            bool last = scale == 3 || least > size * 0.45 || size < _DofBlurs_TexelSize.y * 1.5;
            float lod = Coarseness(size);
            float soft = max(size * 1.8 / sqrt(_DofFocus.w), _DofBlurs_TexelSize.y);
            [loop]
            for (int k = 0; k < points; k++)
            {
                float4 tap = _DofTaps[k];
                float4 uv = float4(at - tap.xy * size * Across(), 0, lod);
                float4 b = tex2Dlod(_DofBlurs, uv);
                float2 layer = before ? b.ba : b.rg;
                // One farther behind spreads no more than this one is blurred.
                float reach = min(Radius(layer), most);
                float part = (scale == 0 ? 1 : 1 - smoothstep(0.3, 0.45, reach / (size * 3))) * (last ? 1 : smoothstep(0.3, 0.45, reach / size));
                // Spread over its own blur's area, each point is that much fainter.
                float w = Reaches(reach, tap.z * size, soft) * tap.w * size * size / max(reach * reach, 1e-8) * part;
                w = layer.y > 1e-3 ? w : 0;
                [branch]
                if (w > 0) sum += (before ? tex2Dlod(_DofBefore, uv) : tex2Dlod(_DofBehind, uv)) * w;
                cover += layer.y * w;
            }
            if (last) break;
            size /= 3;
        }
        cover = saturate(cover / points);
        return sum;
    }

    float4 FragGatherBehind(v2f i) : SV_Target
    {
        float4 here = tex2Dlod(_DofBlurs, float4(i.uv, 0, 0));
        // Beside the avatar the blur is that of the background next to it.
        float4 around = here.g > 0.05 ? here : tex2Dlod(_DofBlurs, float4(i.uv, 0, 2));
        float radius = Radius(around.rg);
        if (radius <= 0) return 0;
        float cover;
        float4 sum = Gather(i.uv, radius, tex2Dlod(_DofReach, float4(i.uv, 0, 0)).b, radius, false, cover);
        sum += tex2Dlod(_DofBehind, float4(i.uv, 0, 0)) * 1e-3;
        return float4(sum.rgb / max(sum.a, 1e-6), saturate(sum.a * 1e4));
    }

    float4 FragGatherBefore(v2f i) : SV_Target
    {
        float2 reach = tex2Dlod(_DofReach, float4(i.uv, 0, 0)).rg;
        if (reach.x <= 0) return 0;
        float cover;
        float4 sum = Gather(i.uv, reach.x, reach.y, 1, true, cover);
        return float4(sum.rgb / max(sum.a, 1e-6), cover);
    }

    float4 FragDepthOfField(v2f i) : SV_Target
    {
        float4 center = tex2D(_MainTex, i.uv);
        // Averaged with the pixels beside it: the depth has no smoothed edges, and the picture keeps its own.
        float behind = 0, before = 0;
        [unroll]
        for (int k = 0; k < 5; k++)
        {
            float2 o = k == 0 ? 0 : k == 1 ? float2(1, 0) : k == 2 ? float2(-1, 0) : k == 3 ? float2(0, 1) : float2(0, -1);
            float b = SignedBlur(Depth(i.uv + o * _Screen.zw)) * _Screen.y;
            float w = k == 0 ? 0.4 : 0.15;
            behind += smoothstep(0.4, 1.8, b) * w;
            // The smoothed edge of what is before holds its colour one pixel past its depth: taken away with it.
            before = max(before, smoothstep(0.4, 1.8, -b));
        }
        float4 behindIt = tex2D(_DofBehind, i.uv);
        float4 beforeIt = tex2D(_DofBefore, i.uv);
        float3 c = lerp(center.rgb, behindIt.rgb, behind * behindIt.a);
        [branch]
        if (before > 0.001) c = lerp(c, Hidden(i.uv), before);
        c = lerp(c, beforeIt.rgb, beforeIt.a);
        return float4(c, center.a);
    }

    // ---- Bloom: what is brighter than the threshold, blurred over a chain of smaller copies ------------------------

    float4 FragPrefilter(v2f i) : SV_Target
    {
        float3 c = Box4(_MainTex, i.uv, _MainTex_TexelSize.xy);
        float brightness = max(c.r, max(c.g, c.b));
        float soft = clamp(brightness - _Bloom.x + _Bloom.y, 0, 2 * _Bloom.y);
        soft = soft * soft / (4 * _Bloom.y + 1e-5);
        float contribution = max(soft, brightness - _Bloom.x) / max(brightness, 1e-5);
        return float4(c * contribution, 1);
    }

    float4 FragDown(v2f i) : SV_Target { return float4(Box4(_MainTex, i.uv, _MainTex_TexelSize.xy), 1); }

    float4 FragUp(v2f i) : SV_Target
    {
        float4 o = _MainTex_TexelSize.xyxy * float4(1, 1, -1, 0);
        float3 s = tex2D(_MainTex, i.uv - o.xy).rgb;
        s += tex2D(_MainTex, i.uv - o.wy).rgb * 2;
        s += tex2D(_MainTex, i.uv - o.zy).rgb;
        s += tex2D(_MainTex, i.uv + o.zw).rgb * 2;
        s += tex2D(_MainTex, i.uv).rgb * 4;
        s += tex2D(_MainTex, i.uv + o.xw).rgb * 2;
        s += tex2D(_MainTex, i.uv + o.zy).rgb;
        s += tex2D(_MainTex, i.uv + o.wy).rgb * 2;
        s += tex2D(_MainTex, i.uv + o.xy).rgb;
        return float4(s / 16, 1);
    }

    // ---- Lens, comic halftone, vignette and grain -----------------------------------------------------------------

    float Aspect() { return _Screen.x * _Screen.w; }

    // Barrel distortion (positive) scaled so the corners stay in the picture.
    float2 Distort(float2 uv)
    {
        float k = _Lens.x;
        if (k == 0) return uv;
        float aspect = Aspect();
        float2 c = (uv - 0.5) * float2(aspect, 1);
        float corner = 0.25 * (aspect * aspect + 1);
        c *= (1 + k * dot(c, c)) / (1 + max(k, 0) * corner);
        return c / float2(aspect, 1) + 0.5;
    }

    // Where the depth or the surface turns sharply: the comic's ink lines.
    float Outline(float2 uv)
    {
        if (_HasDepth < 0.5) return 0;
        float2 t = _Halftone.z * _Screen.zw;
        float4 c = DepthNormal(uv);
        float4 l = DepthNormal(uv - float2(t.x, 0));
        float4 r = DepthNormal(uv + float2(t.x, 0));
        float4 u = DepthNormal(uv + float2(0, t.y));
        float4 d = DepthNormal(uv - float2(0, t.y));
        float dc = c.w > 0 ? c.w : 1e4;
        float jump = abs((l.w > 0 ? l.w : 1e4) - (r.w > 0 ? r.w : 1e4)) + abs((u.w > 0 ? u.w : 1e4) - (d.w > 0 ? d.w : 1e4));
        float depthEdge = saturate(jump / (dc * 0.04) - 0.5);
        float normalEdge = saturate((2 - dot(l.xyz, r.xyz) - dot(u.xyz, d.xyz)) * 1.2 - 0.35);
        return saturate(max(depthEdge, normalEdge));
    }

    float3 Comic(float3 c, float2 uv)
    {
        float luma = Luma(c);
        // The avatar (up to a little behind its view point) gets the whole look and the ink lines; what lies behind
        // keeps half its own shading, so a photo doesn't break into blobs.
        float subject = _HasDepth > 0.5 ? saturate((_Focus + 1.4 - Depth(uv)) / 0.5) : 1;
        // Flat colours in as many tones as chosen: the brightness steps, the hue stays.
        float steps = max(_Comic.x - 1, 1);
        float level = floor(luma * steps + 0.5) / steps;
        float3 flat = saturate(c * (max(level, 0.05) / max(luma, 1e-3)));
        flat = saturate(lerp(Luma(flat).xxx, flat, 1.2));
        flat = lerp(lerp(c, flat, 0.5), flat, subject);
        if (_Comic.y > 0.5)
        {
            // A print screen: ink dots on a 45 degree grid, growing with the darkness until they merge.
            float2 p = uv * _Screen.xy;
            float2 grid = float2(p.x + p.y, p.y - p.x) * 0.70710678 / _Halftone.y;
            float distance = length(frac(grid) - 0.5);
            // A dot's area is the darkness (a mid-grey is half ink), the darkest merging into solid ink.
            float radius = sqrt(saturate(1 - luma) * 0.3183) * 1.06;
            float edge = 1.0 / _Halftone.y;
            float dotMask = 1 - smoothstep(radius - edge, radius + edge, distance);
            flat = lerp(saturate(flat * 1.25 + 0.06), flat * 0.12, dotMask);
        }
        return lerp(flat, float3(0.06, 0.05, 0.08), Outline(uv) * subject);
    }

    // Tones and dots are chosen on the picture as displayed, like a print: in linear light the mid-greys sit so low
    // that they would all fall to ink.
    float3 ComicDisplayed(float3 c, float2 uv)
    {
    #ifdef UNITY_COLORSPACE_GAMMA
        return Comic(saturate(c), uv);
    #else
        return GammaToLinearSpace(Comic(LinearToGammaSpace(saturate(c)), uv));
    #endif
    }

    // ---- Ink bleed and Pencil (PhotoshootSketch.cs; N4N0's photo/sketch.rs does the same) ---------------------------
    // Pixels are counted from the top, as in N4N0 and the saved picture; uv runs from the bottom.

    float3 Stored(float3 c)
    {
    #ifdef UNITY_COLORSPACE_GAMMA
        return c;
    #else
        return float3(DecodeSrgb(c.r), DecodeSrgb(c.g), DecodeSrgb(c.b));
    #endif
    }

    float Grey709(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }

    // The pixel (from the top) under the fragment.
    float2 PixelOf(float2 uv) { return floor(float2(uv.x, 1 - uv.y) * _Screen.xy); }

    float2 UvOf(float2 pixel)
    {
        pixel = clamp(pixel, 0, _Screen.xy - 1);
        return float2((pixel.x + 0.5) * _Screen.z, 1 - (pixel.y + 0.5) * _Screen.w);
    }

    float Table(float row, float i) { return tex2Dlod(_Turbulence, float4((i + 0.5) / 514.0, (row + 0.5) / 36.0, 0, 0)).r; }

    // The specification's noise2 of channels ca and cb of the seed at row `seed` (0, 9, 18, 27).
    float2 Noise2(float seed, float ca, float cb, float x, float y)
    {
        float tx = x + 4096.0, ty = y + 4096.0;
        float ix = floor(tx), iy = floor(ty);
        float bx0 = fmod(ix, 256.0), by0 = fmod(iy, 256.0);
        float bx1 = fmod(bx0 + 1, 256.0), by1 = fmod(by0 + 1, 256.0);
        float rx0 = tx - ix, ry0 = ty - iy;
        float rx1 = rx0 - 1, ry1 = ry0 - 1;
        float i = Table(seed, bx0), j = Table(seed, bx1);
        float b00 = Table(seed, i + by0), b10 = Table(seed, j + by0), b01 = Table(seed, i + by1), b11 = Table(seed, j + by1);
        float sx = rx0 * rx0 * (3 - 2 * rx0), sy = ry0 * ry0 * (3 - 2 * ry0);
        float2 o;
        [unroll] for (int k = 0; k < 2; k++)
        {
            float c = k == 0 ? ca : cb;
            float gx = seed + 1 + 2 * c, gy = seed + 2 + 2 * c;
            float u = rx0 * Table(gx, b00) + ry0 * Table(gy, b00);
            float v = rx1 * Table(gx, b10) + ry0 * Table(gy, b10);
            float a = u + sx * (v - u);
            u = rx0 * Table(gx, b01) + ry1 * Table(gy, b01);
            v = rx1 * Table(gx, b11) + ry1 * Table(gy, b11);
            float b = u + sx * (v - u);
            o[k] = a + sy * (b - a);
        }
        return o;
    }

    // feTurbulence type="fractalNoise" of two channels at a point.
    float2 Fractal2(float seed, float ca, float cb, float2 frequency, int octaves, float2 p)
    {
        float2 v = p * frequency, sum = 0;
        float ratio = 1;
        for (int o = 0; o < octaves; o++)
        {
            sum += Noise2(seed, ca, cb, v.x, v.y) / ratio;
            v *= 2;
            ratio *= 2;
        }
        return saturate((sum + 1) * 0.5);
    }

    // Where the noise is read for a pixel: its centre in pixels of the reference, and the half pixel Chrome adds.
    float2 NoisePoint(float2 pixel, float k) { return (pixel + 0.5) / k + 0.5; }

    // NoisePoint of the sub-point ij of n x n in the pixel (its centre when n is 1).
    float2 SubPoint(float2 pixel, float2 ij, int n, float k) { return (pixel + (ij + 0.5) * (1.0 / n)) / k + 0.5; }

    float4 GreyOf(float2 pixel)
    {
        float4 c = tex2Dlod(_MainTex, float4(UvOf(pixel), 0, 0));
        float a = saturate(c.a);
        return float4(Grey709(Shown(c.rgb)) * a, a, 0, 0);
    }

    float4 FragInkRough(v2f i) : SV_Target
    {
        float2 pixel = PixelOf(i.uv);
        float2 d = _Sketch.x * (Fractal2(0, 0, 1, 0.035, 3, NoisePoint(pixel, _Sketch.y)) - 0.5);
        return GreyOf(floor(pixel + d + 0.5));
    }

    float4 FragPencilGrey(v2f i) : SV_Target { return GreyOf(PixelOf(i.uv)); }

    // One pass of the gaussian or of a box blur: _Kernel's weights, _Soften.x texels each side along _Soften.yz.
    float4 FragSoften(v2f i) : SV_Target
    {
        float2 pixel = PixelOf(i.uv);
        int r = (int)_Soften.x;
        float4 s = 0;
        for (int k = -r; k <= r; k++)
            s += tex2Dlod(_MainTex, float4(UvOf(pixel + _Soften.yz * k), 0, 0)) * _Kernel[k + r];
        return s;
    }

    // The softened grey, bilinear between pixel centres (N4N0's Image::sample), divided by its alpha.
    float SoftGrey(float x, float y)
    {
        float2 f = float2(x, y) - 0.5;
        float2 p0 = floor(f);
        float2 t = f - p0;
        float4 a = tex2Dlod(_SketchTex, float4(UvOf(p0), 0, 0));
        float4 b = tex2Dlod(_SketchTex, float4(UvOf(p0 + float2(1, 0)), 0, 0));
        float4 c = tex2Dlod(_SketchTex, float4(UvOf(p0 + float2(0, 1)), 0, 0));
        float4 d = tex2Dlod(_SketchTex, float4(UvOf(p0 + float2(1, 1)), 0, 0));
        float4 v = lerp(lerp(a, b, t.x), lerp(c, d, t.x), t.y);
        return v.y > 0 ? v.x / v.y : 0;
    }

    float4 Sketched(float tone, float alpha)
    {
        float3 c = lerp(_InkColor.rgb, _PaperColor.rgb, saturate(tone));
        return float4(Stored(c), alpha);
    }

    float4 FragInk(v2f i) : SV_Target
    {
        float2 pixel = PixelOf(i.uv);
        float grain = _Sketch.w;
        int n = (int)_SketchSamples;
        float step = 1.0 / n;
        float sum = 0;
        // Each sub-point its own ink (the bled grey between pixels; at 1 a side, the pixel's own) and fibres, averaged.
        [loop] for (int j = 0; j < n; j++)
            [loop] for (int i = 0; i < n; i++)
            {
                float tone = saturate(9 * SoftGrey(pixel.x + (i + 0.5) * step, pixel.y + (j + 0.5) * step) - 9 * _Sketch.z + 0.5);
                float fibre = Fractal2(9, 0, 0, 0.9, 2, SubPoint(pixel, float2(i, j), n, _Sketch.y)).x;
                float speck = saturate(grain * 0.25 - grain * 0.5 * fibre);
                sum += speck + tone * (1 - speck);
            }
        return Sketched(sum / (n * n), tex2Dlod(_MainTex, float4(UvOf(pixel), 0, 0)).a);
    }

    float4 FragPencil(v2f i) : SV_Target
    {
        float2 pixel = PixelOf(i.uv);
        float4 p = tex2Dlod(_MainTex, float4(UvOf(pixel), 0, 0));
        float k = _Sketch.w;
        float2 centre = pixel + 0.5;
        float taps = _SketchOutline.x;
        float around = 0;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (dx != 0 || dy != 0) around += SoftGrey(centre.x + dx * taps, centre.y + dy * taps);
        float edges = saturate(_SketchOutline.y * (8 * SoftGrey(centre.x, centre.y) - around));
        float tone = pow(saturate(Grey709(Shown(p.rgb))), 1.25 - _Sketch.z * 0.75);
        float s = _Sketch.x;
        float k1 = s * 1.25, k2 = (1 - s) * 0.75;
        float sa = min(k1 + k2, 1);
        float dark = 1 - tone;
        int n = (int)_SketchSamples;
        float lit = 0;
        [loop] for (int j = 0; j < n; j++)
            [loop] for (int i = 0; i < n; i++)
            {
                float2 np = SubPoint(pixel, float2(i, j), n, k);
                float2 a = Fractal2(18, 0, 3, float2(0.012, 0.85), 2, np);
                float2 b = Fractal2(27, 0, 3, float2(0.85, 0.012), 2, np);
                float alpha = 0.65 * a.y + 0.35 * b.y;
                float r = alpha > 0 ? (0.65 * a.x * a.y + 0.35 * b.x * b.y) / alpha : 0;
                float hatch = saturate(2.4 * r - 0.55);
                lit += 1 - clamp(k1 * dark * hatch + k2 * dark, 0, sa) / sa;
            }
        lit /= n * n;
        float o = _Sketch.y * 14;
        float lines = saturate(1 + o * 0.035 - o * edges);
        return Sketched(lit * lines, p.a);
    }

    float4 FragFinal(v2f i) : SV_Target
    {
        float2 uv = Distort(i.uv);
        float2 from = uv - 0.5;
        float shift = _Lens.y * 0.012;
        float4 c = tex2D(_MainTex, uv);
        if (shift > 0)
        {
            c.r = tex2D(_MainTex, uv - from * shift).r;
            c.b = tex2D(_MainTex, uv + from * shift).b;
        }
        c.rgb += tex2D(_BloomTex, uv).rgb * _Bloom.z;
        if (_Halftone.x > 0) c.rgb = ComicDisplayed(c.rgb, uv);
        if (_Lens.z != 0)
        {
            // Darker edges, or brighter ones below zero.
            float2 d = (i.uv - 0.5) * float2(Aspect(), 1);
            float shade = pow(saturate(1 - dot(d, d) * 1.8), 2.2);
            c.rgb = _Lens.z > 0 ? c.rgb * lerp(1, shade, _Lens.z) : lerp(c.rgb, 1, (1 - shade) * -_Lens.z);
        }
        if (_Lens.w > 0)
        {
            // About a pixel wide at 900 pixels high, bigger on larger captures, the same on every render.
            float2 cell = floor(i.uv * _Screen.xy / max(1, _Screen.y / 900));
            float n = Hash(cell + _Halftone.w) + Hash(cell * 1.7 + 3.1 + _Halftone.w) - 1;
            c.rgb += n * _Lens.w * 0.14 * (1 - Luma(saturate(c.rgb)) * 0.55);
        }
        c.rgb = saturate(c.rgb);
        c.a = 1;
        return c;
    }
    ENDCG

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragOcclusion
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragApplyOcclusion
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragDepthOfField
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragPrefilter
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragDown
            ENDCG }
        Pass { Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragUp
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragFinal
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragInkRough
            #pragma target 3.5
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragPencilGrey
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragSoften
            #pragma target 3.5
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragInk
            #pragma target 3.5
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragPencil
            #pragma target 3.5
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragBlurs
            #pragma target 3.5
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragBehind
            #pragma target 3.5
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragBefore
            #pragma target 3.5
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragReach
            #pragma target 3.5
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragReachAround
            #pragma target 3.5
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragGatherBehind
            #pragma target 3.5
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragGatherBefore
            #pragma target 3.5
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragHidden
            #pragma target 3.5
            ENDCG }
    }
}
