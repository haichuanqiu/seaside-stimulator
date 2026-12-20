#ifndef GOOD_WATER_CUTOUTS
#define GOOD_WATER_CUTOUTS
int _GWCutCount;
TEXTURE2D(_GWCutShapes);
float4 CutData(int row, int column) { return LOAD_TEXTURE2D(_GWCutShapes,int2(column,row)); }

bool WaterCutContains(float3 p)
{
    [loop] for (int row=0; row<_GWCutCount; row++)
    {
        float4 lo=CutData(row,0);
        if (lo.y > p.y) break;
        if (any(p<lo.xyz) || any(p>CutData(row,1).xyz)) continue;
        bool inside=true;
        [loop] for (int k=0;k<(int)lo.w;k++)
        {
            if (dot(CutData(row,k+2),float4(p,1))>0) { inside=false; break; }
        }
        if (inside) return true;
    }
    return false;
}

// Negative inside a cut. In the narrow band outside, measure the gap to
// the hull planes in world metres, including for non-uniformly scaled hulls.
float WaterCutEdgeDistance(float3 p, float band)
{
    float nearest = band;
    [loop] for (int row = 0; row < _GWCutCount; row++)
    {
        float4 lo = CutData(row, 0);
        if (lo.y > p.y + band) break;
        if (any(p < lo.xyz - band) || any(p > CutData(row, 1).xyz + band)) continue;
        float gap = -band;
        [loop] for (int k = 0; k < (int)lo.w; k++)
        {
            float4 plane = CutData(row, k + 2);
            gap = max(gap, dot(plane, float4(p, 1)) * rsqrt(max(dot(plane.xyz, plane.xyz), 1e-12)));
            if (gap >= nearest) break;
        }
        if (gap <= 0) return gap;
        nearest = min(nearest, gap);
    }
    return nearest;
}

// Remove the union of dry intervals and start the optical path at the first water.
float WaterPathFromEye(inout float3 eye, float3 ray, float lengthInWater)
{
    float cursor=0, dry=0, firstWater=0;
    float3 end=eye+ray*lengthInWater;
    [loop] for(int step=0;step<_GWCutCount;step++)
    {
        float nearest=lengthInWater, farthest=0;
        [loop] for(int row=0;row<_GWCutCount;row++)
        {
            float4 lo=CutData(row,0);
            if (lo.y > max(eye.y,end.y)) break;
            if(any(max(eye,end)<lo.xyz)||any(min(eye,end)>CutData(row,1).xyz)) continue;
            float enter=cursor, leave=lengthInWater;
            [loop] for(int k=0;k<(int)lo.w;k++)
            {
                float4 plane=CutData(row,k+2);
                float d=dot(plane,float4(eye,1)), v=dot(plane.xyz,ray);
                if(abs(v)<1e-7) { if(d>0) { leave=0; break; } }
                else if(v<0) enter=max(enter,-d/v);
                else leave=min(leave,-d/v);
                if(leave<=enter) break;
            }
            if(leave>enter && (enter<nearest || (enter==nearest && leave>farthest)))
            { nearest=enter; farthest=leave; }
        }
        if(farthest<=nearest) break;
        if (nearest <= firstWater) firstWater = farthest;
        dry+=farthest-nearest;
        cursor=farthest;
    }
    eye += ray * firstWater;
    return max(0, lengthInWater - dry);
}
#endif
