// The space sky of Spaceport Alpha and Sky Garden: a real 360 degree photo of the whole sky (ESO Milky Way panorama,
// imported as a cubemap; Assets/Texture2D/Sky/ESO_MilkyWay.jpg. Credit: ESO/S. Brunier, CC BY 4.0,
// https://www.eso.org/public/images/eso0932a/) with
// - a tilt and heading, so the Milky Way arcs across the sky instead of lying on the horizon.
// - small twinkling stars up in the sky (not near the horizon). They are computed per screen pixel, so they stay sharp
//   at every resolution. Each star shimmers softly; some flash brightly once per cycle (about every 5 seconds, each at
//   its own moment). Only on the dark parts of the sky, not over the bright Milky Way.
// - a shooting star every 15 seconds: a thin sharp white streak with a cyan-blue glowing head, tapering ends and a
//   faint warm tail end, somewhere in the upper sky.
Shader "UberStrike/Skybox Milky Way"
{
    Properties
    {
        _Tint ("Tint Color", Color) = (.5, .5, .5, .5)
        [Gamma] _Exposure ("Exposure", Range(0, 8)) = 1.0
        [NoScaleOffset] _Tex ("Sky (Cubemap, HDR)", Cube) = "grey" {}
        _Tilt ("Tilt (degrees, lifts the Milky Way off the horizon)", Range(-90, 90)) = 60
        _Heading ("Heading (degrees)", Range(0, 360)) = 0

        _StarDensity ("Star Grid (cells per cube face side)", Range(4, 120)) = 40
        _StarAmount ("Star Amount (share of cells with a star)", Range(0, 1)) = 0.35
        _StarSize ("Star Size (screen pixels)", Range(0.5, 6)) = 2.1
        _StarBrightness ("Star Brightness", Range(0, 4)) = 1.6
        _StarMask ("Hide Stars On Bright Sky", Range(0, 8)) = 2.5
        _TwinklePeriod ("Flash Period (seconds)", Range(0.5, 30)) = 5
        _FlashShare ("Share Of Stars That Flash", Range(0, 1)) = 0.35
        _StarsFrom ("Stars Start (height above the horizon, 0..1)", Range(-1, 1)) = 0.2
        _StarsFull ("Stars Full (height above the horizon, 0..1)", Range(-1, 1)) = 0.55

        _MeteorPeriod ("Shooting Star Every (seconds)", Range(1, 120)) = 15
        _MeteorDuration ("Shooting Star Duration (seconds)", Range(0.3, 6)) = 2.8
        _MeteorBrightness ("Shooting Star Brightness", Range(0, 4)) = 1.8
        [Toggle] _MeteorPreview ("Shooting Star Preview (always straight ahead +Z)", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            samplerCUBE _Tex;
            half4 _Tex_HDR;
            half4 _Tint;
            half _Exposure;
            float _Tilt;
            float _Heading;
            float _StarDensity;
            float _StarAmount;
            float _StarSize;
            float _StarBrightness;
            float _StarMask;
            float _TwinklePeriod;
            float _FlashShare;
            float _StarsFrom;
            float _StarsFull;
            float _MeteorPeriod;
            float _MeteorDuration;
            float _MeteorBrightness;
            float _MeteorPreview;

            struct appdata_t
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 dir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float Hash (float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Where the photo is looked up: turned by the heading, then tilted around the X axis.
            float3 SkyDir (float3 d)
            {
                float s, c;
                sincos(radians(_Heading), s, c);
                d = float3(d.x * c - d.z * s, d.y, d.x * s + d.z * c);
                sincos(radians(_Tilt), s, c);
                return float3(d.x, d.y * c - d.z * s, d.y * s + d.z * c);
            }

            // Cube face (0..5) and position on it (0..1), for the star grid.
            float2 FaceUV (float3 d, out float face)
            {
                float3 a = abs(d);
                if (a.z >= a.x && a.z >= a.y) { face = d.z > 0 ? 0 : 1; return 0.5 + 0.5 * float2(d.z > 0 ? d.x : -d.x, d.y) / a.z; }
                if (a.x >= a.y) { face = d.x > 0 ? 2 : 3; return 0.5 + 0.5 * float2(d.x > 0 ? -d.z : d.z, d.y) / a.x; }
                face = d.y > 0 ? 4 : 5;
                return 0.5 + 0.5 * float2(d.x, d.y > 0 ? -d.z : d.z) / a.y;
            }

            // One star per grid cell (or none), away from the cell edges so it is never cut. Its size is measured in
            // screen pixels, so it is a crisp dot whatever the resolution or field of view. The pixel size comes from
            // the view direction (smooth everywhere), not from the face position, which jumps where two cube faces
            // meet and would draw a dotted line along the edge.
            float3 Stars (float2 uv, float face, float3 sd)
            {
                float2 g = uv * _StarDensity;
                float3 a3 = abs(sd);
                float cellsPerPixel = length(fwidth(sd)) * 0.5 * _StarDensity / max(max(a3.x, a3.y), a3.z);
                float2 pixelsPerUnit = 1.0 / max(cellsPerPixel, 1e-5);
                float2 cell = floor(g);
                float2 seed = cell + face * 97.13;

                float exists = step(Hash(seed), _StarAmount);
                float2 pos = cell + 0.2 + 0.6 * float2(Hash(seed + 11.1), Hash(seed + 23.7));
                float d = length((g - pos) * pixelsPerUnit);

                float bright = 0.3 + 0.7 * Hash(seed + 7.9);
                float size = _StarSize * (0.7 + 0.6 * Hash(seed + 5.3));

                // Soft shimmer for every star, at its own speed.
                float phase = Hash(seed + 3.3);
                float shimmer = 0.7 + 0.3 * sin(_Time.y * (1.0 + 2.5 * Hash(seed + 9.1)) + phase * 6.2832);

                // Some stars flash once per period, each at its own moment: a short bright pulse (about 0.4 s).
                float flashes = step(Hash(seed + 17.3), _FlashShare);
                float f = frac(_Time.y / _TwinklePeriod + phase) - 0.5;
                float pulse = flashes * exp(-f * f * _TwinklePeriod * _TwinklePeriod * 35.0);

                float radius = size * (1.0 + 0.8 * pulse);
                float core = saturate(1.0 - d / radius);
                core *= core;
                // A faint cross glint while flashing.
                float2 a = abs((g - pos) * pixelsPerUnit);
                float glint = pulse * saturate(1.0 - min(a.x, a.y) / 0.9) * saturate(1.0 - max(a.x, a.y) / (radius * 5.0));

                float intensity = exists * (core * bright * (shimmer + 3.0 * pulse) + glint * 0.8);
                float3 tint = lerp(float3(0.78, 0.88, 1.0), float3(1.0, 0.94, 0.82), Hash(seed + 31.7));
                return tint * intensity * _StarBrightness;
            }

            // A shooting star once per period, crossing a big part of the sky (about 125 degrees in 2.8 s) fairly flat, from
            // one side to the other, 20 to 45 degrees high, so it is easy to see from anywhere on the map. It moves along a great circle; the line is measured in screen pixels, so it is razor sharp:
            // a white core about 3 px wide at the head that thins out to nothing at the tail, a soft blue-white glow
            // around it, a cyan-blue glow at the head and a faint warm tint at the far tail end.
            float3 ShootingStar (float3 d)
            {
                float t = _Time.y + _MeteorPeriod - 3.0;   // the first one 3 s after the level starts
                float n = floor(t / _MeteorPeriod);
                float age = t - n * _MeteorPeriod;
                if (age > _MeteorDuration) return 0;
                float life = age / _MeteorDuration;

                float az = Hash(float2(n, 1.7)) * 6.2832;
                float el = radians(20.0 + 25.0 * Hash(float2(n, 5.3)));
                if (_MeteorPreview > 0.5) { az = 0; el = radians(35.0); }
                float slant = radians(5.0 + 20.0 * Hash(float2(n, 9.1)));
                float side = Hash(float2(n, 13.7)) > 0.5 ? 1.0 : -1.0;

                float3 m = float3(cos(el) * sin(az), sin(el), cos(el) * cos(az));     // middle of the path
                float3 down = normalize(float3(0, -1, 0) - m * dot(m, float3(0, -1, 0)));
                float3 east = normalize(cross(down, m));
                float3 p = normalize(east * side * cos(slant) + down * sin(slant));   // direction of travel at m
                float3 nrm = cross(m, p);

                float phi = atan2(dot(d, p), dot(d, m));   // angle along the path, 0 at m
                float off = dot(d, nrm);                    // angle off the path (radians, small)
                float px = max(fwidth(off), 1e-6);          // one screen pixel, in radians

                const float sweep = 1.1;                    // the head travels from -sweep to +sweep (about 125 degrees)
                const float trail = 0.55;                   // full trail length (about 30 degrees)
                float head = lerp(-sweep, sweep, life);
                float len = min(trail, head + sweep + 0.02);
                float behind = head - phi;                  // >0 behind the head
                float k = behind / len;                     // 0 at the head, 1 at the tail end
                float offPx = abs(off) / px;

                // Fade in fast, burn out at the end.
                float fade = saturate(life * 15.0) * saturate((1.0 - life) * 3.0);

                float inTrail = step(0.0, behind) * step(behind, len);
                float along = pow(saturate(1.0 - k), 1.2);
                float width = lerp(1.7, 0.35, k);                                     // core half width in pixels
                float core = inTrail * saturate(width + 0.5 - offPx) * along;
                float halo = inTrail * exp(-offPx * offPx / 20.0) * along * 0.45;

                // Head: a small bright cyan-blue bloom right at the front.
                float2 h = float2((phi - head) / px, offPx);
                float hd2 = dot(h, h);
                float bloom = exp(-hd2 / 45.0) + 0.3 * exp(-hd2 / 1000.0);

                float3 coreColor = lerp(float3(1.0, 1.0, 1.0), float3(0.75, 0.88, 1.0), saturate(k * 1.5));
                coreColor = lerp(coreColor, float3(1.0, 0.72, 0.45), smoothstep(0.7, 1.0, k));
                float3 c = coreColor * core * 1.6
                         + float3(0.55, 0.78, 1.0) * halo
                         + float3(0.35, 0.85, 1.0) * bloom * 1.3;
                return c * fade * _MeteorBrightness * saturate(d.y * 6.0);
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 sd = SkyDir(d);
                half3 c = DecodeHDR(texCUBE(_Tex, sd), _Tex_HDR) * _Tint.rgb * unity_ColorSpaceDouble.rgb * _Exposure;

                // Stars only up in the sky (they fade in above the horizon) and only where the sky is dark. They sit
                // on the photo (tilted with it), so they turn with the sky.
                float face;
                float2 uv = FaceUV(sd, face);
                float lum = dot(c, float3(0.299, 0.587, 0.114));
                float up = smoothstep(_StarsFrom, _StarsFull, d.y);
                c += Stars(uv, face, sd) * saturate(1.0 - lum * _StarMask) * up;
                c += ShootingStar(d);
                return half4(c, 1);
            }
            ENDCG
        }
    }

    Fallback "Skybox/Cubemap"
}
