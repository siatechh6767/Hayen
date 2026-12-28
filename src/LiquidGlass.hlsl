// Liquid Glass: rounded-rect lens that bends and lights the blurred backdrop.
sampler2D src : register(s0);
float2 size     : register(c0); // panel size (DIP)
float  radius   : register(c1);
float  depth    : register(c2); // width of the bent rim
float  strength : register(c3); // refraction distance
float  tint     : register(c4); // white veil
float  gain     : register(c5); // backdrop brightness
float  rim      : register(c6); // edge light
float2 ptr      : register(c7); // pointer position (DIP)
float  glow     : register(c8); // pointer light
float  shade    : register(c9); // dark edge, for light mode
float3 hue      : register(c10); // colour of the glass, white for the grey themes

float4 main(float2 uv : TEXCOORD) : COLOR
{
    float2 p = uv * size;
    float2 c = p - size * 0.5;
    float  r = min(radius, min(size.x, size.y) * 0.5);
    float2 q = abs(c) - (size * 0.5 - r);
    float2 m = max(q, 0);
    float  d = length(m) + min(max(q.x, q.y), 0) - r;     // < 0 inside
    float2 n = (q.x > 0 && q.y > 0) ? normalize(m + 1e-4)
             : (q.x > q.y ? float2(1, 0) : float2(0, 1));
    n *= float2(c.x < 0 ? -1 : 1, c.y < 0 ? -1 : 1);

    float t = saturate(1 + d / depth);                    // 0 centre .. 1 edge
    float bend = 1 - sqrt(saturate(1 - t * t));
    float2 s = saturate(uv - n * bend * strength / size);
    float  l = dot(tex2D(src, s).rgb, float3(.299, .587, .114));

    float lit = l * gain + tint + t * t * 0.035;
    // light from top-left, bounced at bottom-right
    float facing = dot(n, normalize(float2(-0.55, -0.83)));
    float edge = saturate(1.6 + d) * saturate(1 - d);
    lit += edge * rim * (0.16 + 0.84 * pow(abs(facing), 2.2) * (facing > 0 ? 1 : 0.55));
    if (shade > 0) lit = min(lit, 0.985) - edge * shade * (facing < 0 ? 1 : 0.6);
    float2 g = (p - ptr) / 170;
    float spot = exp(-dot(g, g));
    lit += glow * spot * (0.07 + edge * 0.55);

    lit = saturate(lit);
    float a = saturate(0.5 - d);
    return float4(lit * hue * a, a);
}
