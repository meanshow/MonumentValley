Shader "MonumentValley/OverlayShade"
{
    // 角色专用的"永远在最上层"着色器。
    //
    // 为什么不改 URP Lit：Lit.shader 里 ZTest LEqual 是硬编码在各个 Pass 里的，
    // 不在材质属性表里，材质面板上改不了。而 ZTest LEqual 就是"被深度测试挡住"的原因。
    //
    // 做法：
    //   ZTest Always  → 完全不参与深度比较，永远盖在场景之上
    //   Queue Overlay → 在所有不透明物体之后绘制
    //   队列内按距离从远到近排序，所以角色自己的身体/头/脚下圆片之间排序仍然正确
    //
    // 光照不用 URP 的管线光照，改用固定方向 + 硬边明暗两档：
    // 这个风格的假光照本来就是两档色，不需要真实的光照计算，
    // 好处是不依赖任何 pipeline include，换管线也能编译。

    Properties
    {
        _BaseColor ("基色", Color) = (0.37, 0.66, 0.74, 1)
        _Shadow ("暗部系数", Range(0, 1)) = 0.72
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Overlay" }

        Pass
        {
            Name "MVOverlay"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            ZTest Always
            ZWrite On
            Cull Back
            Blend Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _BaseColor;
            float _Shadow;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 n   : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // 和场景主光 Directional Light (52, -28, 0) 的入射方向对齐，
                // 让角色身上的明暗和台面一致，不会显得是另贴上去的
                static const float3 L = float3(0.4463, 0.7894, -0.4221);
                float ndl = saturate(dot(normalize(i.n), L));
                float k = lerp(_Shadow, 1.0, ndl);
                return fixed4(_BaseColor.rgb * k, 1.0);
            }
            ENDCG
        }
    }

    Fallback Off
}
