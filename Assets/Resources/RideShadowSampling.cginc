sampler2D _RideShadowAtlas;
float4 _RideShadowBoxes[4];
float3 _RideShadowU, _RideShadowV, _RideShadowL;
half _RideShadowStrength;

half SilhouetteSample(float2 uv, float receiver, float scale)
{
    half2 mask = tex2Dlod(_RideShadowAtlas, float4(uv,0,0)).rg;
    float separation = (mask.g / max(.0039, mask.r) - receiver) / scale;
    return mask.r * smoothstep(-.09, .02, separation) / (1 + .032 * max(0, separation));
}

half RideSilhouette(float3 lightSpace, float4 box, float tile)
{
    float3 local = (lightSpace - box.xyz) * box.w + .5;
    UNITY_BRANCH if (box.w <= 0 || max(abs(local.x-.5), abs(local.y-.5)) >= .49 || local.z > 1) return 0;
    float2 uv = float2((tile + local.x) * .25, local.y);
    // The penumbra widens as an airborne caster separates from the receiving snow.
    float distanceAlongLight = max(0, (.5 - local.z) / box.w);
    float2 spread = min(2.8, .55 + distanceAlongLight * .13) / float2(768,192);
    return .25 * (SilhouetteSample(uv+spread,local.z,box.w) + SilhouetteSample(uv-spread,local.z,box.w)
                + SilhouetteSample(uv+float2(spread.x,-spread.y),local.z,box.w)
                + SilhouetteSample(uv+float2(-spread.x,spread.y),local.z,box.w));
}

half SnowShadow(float3 lightSpace)
{
    half rider = RideSilhouette(lightSpace, _RideShadowBoxes[0], 0);
    half bird = RideSilhouette(lightSpace, _RideShadowBoxes[1], 1);
    half yeti = RideSilhouette(lightSpace, _RideShadowBoxes[2], 2);
    half sled = RideSilhouette(lightSpace, _RideShadowBoxes[3], 3);
    return 1 - _RideShadowStrength * max(max(rider,bird), max(yeti,sled));
}
