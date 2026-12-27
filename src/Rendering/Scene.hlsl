// The build supplies SCALE, DENSITY, SHORE and GROUND from the simulation.
Texture2D<float4> instances : register(t0);
Texture2D<uint> atlas : register(t1);
Texture2D<float4> scene : register(t2);
Texture2D<float4> sky : register(t3);
Texture2D<float> wave : register(t4);
Texture2D<float4> rows : register(t5);
Texture2D<float4> shoreline : register(t6);

// Composite the cached terrain and the current light field once per sky update.
// BGRA8 render targets saturate each channel, matching Rgb.Add on the CPU.
float4 BackgroundPS(float4 position : SV_Position) : SV_Target
{
    int2 p = int2(position.xy);
    return float4(scene[p].rgb + sky[p].rgb, sky[p].a);
}

// The cached alpha is the material response of each ridge, cloud and wood glyph.
// Replace the background copy only for a pulse or a clearing sky.
int2 lightning()
{
    return int2(rows[int2((1440 - SHORE) * 2 + 1, 0)].xy);
}

float3 highlight(int strength)
{
    return floor(float3(145, 186, 255) * strength / 256);
}

float4 FlashPS(float4 position : SV_Position) : SV_Target
{
    int2 p = int2(position.xy);
    float clouds = rows[int2((1440 - SHORE) * 2 + 1, 0)].w;
    if (clouds > 0)
    {
        float3 a = round(scene[p].rgb * 255), b = round(sky[p].rgb * 255);
        return float4(floor(lerp(a, b, clouds / 256)) / 255, 1);
    }
    int2 bolt = lightning();
    int d = max(0, 2048 - abs((int)((uint)p.x * SCALE / DENSITY) - bolt.y));
    int exposure = bolt.x * (44 + ((d * d * 212) >> 22)) >> 8;
    float4 base = scene[p];
    int strength = (int)round(base.a * 255) * exposure >> 8;
    return float4(base.rgb + highlight(strength) / 255, 1);
}

float3 rgb(uint ink)
{
    return float3((ink >> 16) & 255, (ink >> 8) & 255, ink & 255);
}

struct Sprite
{
    float4 position : SV_Position;
    nointerpolation float4 data : TEXCOORD0;
    nointerpolation float4 shape : TEXCOORD1;
    float2 local : TEXCOORD2;
};

Texture2D<float4> motion : register(t7);

Sprite place(uint vertex, uint id, bool blossom)
{
    int2 cell = int2((id % 128) * 2, id / 128);
    Sprite s;
    s.data = instances[cell];
    s.shape = instances[cell + int2(1, 0)];
    if (blossom)
    {
        float3 spring = motion[int2((int)s.shape.y, 0)].xyz;
        float2 shift = float2(spring.x + spring.y * s.shape.z, spring.z * s.shape.w);
        // Match BlossomInk in world space before pixel rounding. Lightning
        // reuses the resident canopy and the same spring motion as clear skies.
        float4 storm = rows[int2((1440 - SHORE) * 2 + 1, 0)];
        if (storm.x > 0)
        {
            float2 anchorPosition = s.data.xy + shift;
            int dx = (int)((anchorPosition.x - 1788) * storm.z);
            int side = (int)((uint)abs(dx) / 7u);
            int exposure = 206 - ((int)anchorPosition.y >> 3) - (dx < 0 ? -side : side);
            int gain = min(230, ((int)storm.x * max(12, exposure)) >> 8);
            uint3 litColor = min(255u, (uint3)rgb((uint)s.data.z) + ((uint3(157,202,255) * (uint)gain) >> 8));
            s.data.z = (litColor.r << 16) | (litColor.g << 8) | litColor.b;
        }
        // Round the small displacement separately to preserve subpixel motion.
        float2 anchor = floor(s.data.xy * .5) * 2;
        float2 pixels = float2(DENSITY, 1) / SCALE;
        s.data.xy = anchor * pixels + floor((s.data.xy - anchor + shift) * pixels + .5);
    }
    float radius = s.data.w >= 0 || s.shape.z == 0 ? s.shape.x : -s.data.w;
    // A tile may contain a narrow rotated character. Restrict rasterization
    // to its own visible bounds, keeping the original center and texels.
    float2 extent = float2(radius, radius);
    if (s.data.w >= 0)
    {
        uint packed = (uint)s.data.w;
        extent = float2((packed >> 11) & 15, (packed >> 15) & 15);
        s.data.w = packed & 2047;
    }
    // Rain only touches columns between the two ends of the streak.
    if (!blossom && s.data.w < 0 && s.shape.z < 0)
        extent.x = min(radius, abs(s.shape.x));
    float2 corner = float2(vertex & 1, vertex >> 1);
    // Pixel centers stay half a texel inside the same sprite on every output.
    s.local = corner * (2 * extent + 1) - extent;
    float2 pos = s.data.xy + s.local;
    s.position = float4(pos * float2(2.0 / (2560 * DENSITY), -2.0 / 1440) * SCALE + float2(-1, 1), 0, 1);
    return s;
}

Sprite SpriteVS(uint vertex : SV_VertexID, uint id : SV_InstanceID)
{
    return place(vertex, id, false);
}

Sprite CanopyVS(uint vertex : SV_VertexID, uint id : SV_InstanceID)
{
    return place(vertex, id, true);
}

float4 SpritePS(Sprite s) : SV_Target
{
    int2 offset = int2(floor(s.local));
    float3 ink = rgb((uint)s.data.z);
    int slot = (int)s.data.w;
    if (slot >= 0)
    {
        int radius = (int)s.shape.x;
        int2 tile = int2(slot & 63, slot >> 6) * (radius * 2 + 1);
        float a = atlas[tile + radius + offset];
        if (a == 0) discard;
        a += 1;
        return float4(floor(ink * a / 256) / 255, floor(a * 2 / 5) / 256);
    }

    float4 shape = s.shape;
    if (shape.z < 0)
    {
        int length = -slot;
        int drift = offset.y * (int)shape.x;
        int column = (int)((uint)abs(drift) / (uint)length);
        if (offset.x != (drift < 0 ? -column : column)) discard;
        uint power = (uint)((length + offset.y) * 127) / (uint)length;
        return float4(floor(ink * power / 256) / 255, 0);
    }
    if (shape.z == 0)
    {
        float radius = -slot;
        float brightness = floor(255 * radius / (radius + dot(offset, offset) * 12));
        return float4(floor(ink * brightness / 256) / 255, 0);
    }

    // A petal rolls around its long axis, with a curved lip and a pale highlight.
    float u = dot(offset, shape.xy) / shape.z;
    float v = dot(offset, float2(-shape.y, shape.x)) / abs(shape.w) - .32 * u * u;
    float d = u * u + v * v * (1 + .42 * u);
    float intensity = s.data.z * saturate((1.25 - d) * 2.8) * (.89 - .25 * u);
    uint3 palette = uint3(rows[int2((1440 - SHORE) * 2, 0)].xyz);
    ink = rgb(v < -.36 ? palette.x : (shape.w < 0 ? palette.y : palette.z));
    return float4(floor(ink * intensity) / 255, 0);
}

struct Screen
{
    float4 position : SV_Position;
    float2 panorama : TEXCOORD0;
};

Screen ScreenVS(uint id : SV_VertexID)
{
    // SV_Position becomes local to the back buffer after viewport clipping.
    float2 xy = float2(id == 1, id == 2);
    Screen s;
    s.panorama = xy * float2(2560 * DENSITY, 1440) * (2.0 / SCALE);
    s.position = float4(xy * float2(4, -4) + float2(-1, 1), 0, 1);
    return s;
}

// The guarded simulation stays contiguous. A 512-float upload row avoids
// a separate managed/native copy for each of the 161 logical wave rows.
float heightAt(uint index)
{
    return wave[int2(index & 511, index >> 9)];
}

// One address, attenuation and tint per wave column and reflection row.
// The final pass still resolves every individual reflected glyph texel.
Texture2D<uint2> reflection : register(t9);
uint2 ReflectionPS(float4 pos : SV_Position) : SV_Target
{
    int cell = (int)pos.x;
    int j = (int)pos.y * SCALE;
    int x = cell * 8;

    // Match the CPU's paired scanlines below the island and the 8x3 wave grid.
    if (SCALE == 1 && j >= GROUND - SHORE)
        j += j - (GROUND - SHORE);
    const uint stride = 2560 / 8 + 2;
    uint k = cell + 1 + stride * (1 + (uint)j / 3u);
    float gx = heightAt(k + 1) - heightAt(k - 1);
    float gy = heightAt(k + stride) - heightAt(k - stride);
    int4 row = int4(rows[int2(j * 2, 0)]);
    int4 lighting = int4(rows[int2(j * 2 + 1, 0)]);
    int dx = row.x;
    int mix = j < GROUND - SHORE ? 0 : (int)((uint)clamp(717 - abs(x - 1788), 0, 265) * 256u / 265u);
    int sx = clamp(x + dx + (int)(28 * gx), 0, 2560 - 8);
    int sy = clamp(row.y + (((row.z - row.y) * mix) >> 8) + (int)(gy * 32),
        0, SHORE - 1 + ((mix * (GROUND - SHORE)) >> 8));
    int light = min(105, (int)(max(0.0, gy * .85 + gx * .35) * 98));
    int band = abs(x - lighting.y + dx * 3), spread = 54 + (j >> 2);
    if (band < spread)
        light += (int)((uint)max(0, lighting.x * (spread - band)) / (uint)spread) >> 1;
    float3 tint = rgb(lighting.z) + floor(rgb(lighting.w) * min(68, light) / 256);
    int2 bolt = lightning();
    if (bolt.x != 0)
    {
        int reach = 118 + (j >> 2);
        int path = max(0, reach - abs(x - bolt.y + dx * 4));
        int glint = (int)((uint)(bolt.x * path) / (uint)reach) * (18 + min(160, light * 5)) >> 8;
        tint += highlight(glint);
    }
    int power = clamp(row.w + (int)(gy * 42), 12, 157);
    uint3 color = min((uint3)tint, 255u);
    // 13 bits for X, 11 for Y and 8 for the reflection gain.
    uint address = (uint)sx * DENSITY / SCALE | (((uint)sy / SCALE) << 13) | ((uint)power << 24);
    return uint2(address, color.r << 16 | color.g << 8 | color.b);
}

float4 water(int2 p, bool upper)
{
    const int span = 8 * DENSITY / SCALE;
    int row = p.y - SHORE / SCALE;
    if (!upper && SCALE == 1)
        row = GROUND - SHORE + ((p.y - GROUND) >> 1);
    uint2 sampleData = reflection[int2((uint)p.x / (uint)span, row)];
    int2 source = int2((sampleData.x & 8191u) + (p.x & (span - 1)), (sampleData.x >> 13) & 2047u);
    float power = sampleData.x >> 24;
    float3 tint = rgb(sampleData.y);
    float3 mirrored = scene[source].rgb;
    if (!upper && source.y >= SHORE / SCALE)
        mirrored = shoreline[source - int2(0, SHORE / SCALE)].rgb;
    return float4((tint + floor(round(mirrored * 255) * power / 256)) / 255, 1);
}

// Resolve this strip first. The lower lake can reflect both the island
// and the already shaded water between the island and the far shore.
float4 ShorePS(float4 position : SV_Position) : SV_Target
{
    int2 p = int2(position.xy) + int2(0, SHORE / SCALE);
    // A wave cell can straddle the terrain. Resolve coverage at pixel precision.
    float4 reflected = water(p, true);
    return any(sky[p].rgb) ? float4(scene[p].rgb, 1) : reflected;
}

float4 LakePS(Screen s) : SV_Target
{
    int2 p = int2(s.panorama);
    float4 result = 0;
    [branch] if (p.y < SHORE / SCALE) result = float4(scene[p].rgb, 1);
    else if (p.y < GROUND / SCALE) result = float4(shoreline[p - int2(0, SHORE / SCALE)].rgb, 1);
    else result = water(p, false);
    return result;
}

Texture2D<float4> mist : register(t8);
SamplerState linearClamp : register(s0);

// Fuse the two atmospheric fields with the output pass. Panorama pixels
// stay continuous even when the viewport starts on another display.
float4 AirPS(Screen s) : SV_Target
{
    float4 base = LakePS(s);
    float4 air = rows[int2((1440 - SHORE) * 2 + 2, 0)];
    float2 p = floor(s.panorama);
    float2 grid = float2(.25 / DENSITY, .25) * SCALE;
    float3 light = 0;
    // At the leftmost sun position (x=721) the first 15 grid
    // columns carry no light. The rainbow begins farther right still.
    [branch] if (air.x > 0 && p.y < 960 / SCALE && p.x >= 768 * DENSITY / SCALE)
    {
        float2 uv = (p * grid + .5) / float2(641,241);
        float4 beam = floor(sky.SampleLevel(linearClamp,uv,0) * 255 + .0001);
        light = floor(rgb((uint)air.x) * beam.a / 256) + floor(beam.rgb * air.y / 256);
    }
    [branch] if (air.z > 0 && p.y >= 792 / SCALE && p.y < 1048 / SCALE)
    {
        p -= float2(air.w,792 / SCALE);
        if (p.x < 0) p.x += 2560 * DENSITY / SCALE;
        float2 uv = (p * grid + .5) / float2(641,65);
        float fog = floor(mist.SampleLevel(linearClamp,uv,0).a * 255 + .0001);
        light += floor(rgb((uint)air.z) * fog / 256);
    }
    return float4(base.rgb + light / 255, 1);
}
