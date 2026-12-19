Texture2D<float4> frame : register(t0);
Texture3D<float4> table : register(t1);
SamplerState linearClamp : register(s0);
float4 VS(uint id : SV_VertexID) : SV_POSITION {
    return float4(id==1?3:-1,id==2?-3:1,0,1);
}
float4 PS(float4 pos : SV_POSITION) : SV_Target {
    float3 rgb=frame.Load(int3(pos.xy,0)).rgb;
    return float4(table.SampleLevel(linearClamp,(rgb*64+.5)/65,0).rgb,1);
}
