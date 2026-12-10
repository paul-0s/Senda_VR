// Viento para la vegetación de Senda (lo usa el Shader Graph "Senda/VegetacionViento").
// Mueve los vértices según su altura sobre la base del objeto: la base queda quieta
// y la copa / las puntas se mecen. Cada planta tiene un desfase según su posición
// en el mundo, para que no se muevan todas sincronizadas.

#ifndef SENDA_VIENTO_VEGETACION_INCLUDED
#define SENDA_VIENTO_VEGETACION_INCLUDED

void VientoVegetacion_float(float3 PosOS, float Fuerza, float Velocidad, float2 Direccion,
                            float Altura, float Temblor, out float3 Out)
{
#if defined(SHADERGRAPH_PREVIEW)
    Out = PosOS;
#else
    // Posiciones absolutas en el mundo (HDRP trabaja relativo a la cámara)
    float3 origenWS = GetAbsolutePositionWS(TransformObjectToWorld(float3(0.0, 0.0, 0.0)));
    float3 posWS    = GetAbsolutePositionWS(TransformObjectToWorld(PosOS));

    float t = _TimeParameters.x * Velocidad;
    float fase = dot(origenWS.xz, float2(0.173, 0.091));

    // Cuánto se dobla este vértice: 0 en la base y 1 a la altura "Altura".
    // Como todos los materiales de un árbol usan la misma Altura, el tronco y las hojas
    // se mueven juntos; un arbusto bajito se mueve poco y la copa de un árbol alto, harto.
    float alto = posWS.y - origenWS.y;
    float h = saturate(alto / max(Altura, 0.01));
    float doblar = h * (0.4 + 0.6 * h);

    // Ráfagas: mezcla de dos ondas lentas, casi siempre empujando hacia la dirección del viento
    float2 dir = normalize(Direccion + float2(1e-4, 0.0));
    float rafaga = 0.55 + 0.35 * sin(t + fase) + 0.2 * sin(t * 2.31 + fase * 1.7);
    float3 desp = float3(dir.x, 0.0, dir.y) * (rafaga * Fuerza * doblar);

    // Balanceo lateral suave
    float lado = sin(t * 0.83 + fase * 2.3) * 0.35 * Fuerza * doblar;
    desp += float3(-dir.y, 0.0, dir.x) * lado;

    // Temblor rápido de las hojas
    float temb = sin(t * 6.7 + dot(posWS, float3(3.1, 2.3, 4.7))) * Temblor * saturate(alto / 0.4);
    desp += float3(temb, temb * 0.6, -temb * 0.8);

    // Al doblarse, la punta baja un poco (para que no se estire)
    desp.y -= length(desp.xz) * 0.35 * doblar;

    Out = PosOS + TransformWorldToObjectDir(desp, false);
#endif
}

void VientoVegetacion_half(half3 PosOS, half Fuerza, half Velocidad, half2 Direccion,
                           half Altura, half Temblor, out half3 Out)
{
    float3 r;
    VientoVegetacion_float(PosOS, Fuerza, Velocidad, Direccion, Altura, Temblor, r);
    Out = r;
}

void ColorBase_float(float4 Textura, float4 Tinte, out float3 Color)
{
    Color = Textura.rgb * Tinte.rgb;
}

void ColorBase_half(half4 Textura, half4 Tinte, out half3 Color)
{
    Color = Textura.rgb * Tinte.rgb;
}

#endif
