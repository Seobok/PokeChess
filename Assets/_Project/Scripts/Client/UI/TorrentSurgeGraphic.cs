using System;
using UnityEngine;
using UnityEngine.UI;
using PokeChess.Core.Battle;

namespace PokeChess.Client.UI
{
    // The crest crosses the unit anchors on the same discrete ticks as AdvanceWaves.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TorrentSurgeGraphic : MaskableGraphic
    {
        int team;
        long start;
        float cell, direction, age, opacity, rear, limit;
        const int Columns = 192;
        static readonly Color32 Deep = new(10, 53, 142, 195);
        static readonly Color32 Blue = new(11, 111, 219, 232);
        static readonly Color32 Surf = new(16, 199, 235, 248);
        static readonly Color32 Mint = new(91, 251, 244, 255);
        static readonly Color32 Foam = new(214, 255, 255, 255);

        internal static TorrentSurgeGraphic Create(Transform root, int team, long start)
        {
            var go = new GameObject("Torrent_SurgeFront", typeof(RectTransform), typeof(TorrentSurgeGraphic));
            var wave = go.GetComponent<TorrentSurgeGraphic>();
            wave.rectTransform.SetParent(root, false);
            wave.team = team;
            wave.start = start;
            wave.raycastTarget = false;
            CombatDepthAnchor.SetLayer(wave.rectTransform, CombatDepthLayer.Wave);
            return wave;
        }

        internal void Draw(Func<int,int,Vector2> point, double tick, int rate)
        {
            double elapsed = tick - start;
            age = (float)(elapsed / rate);
            enabled = age >= 0 && age < 1.45f;
            if (!enabled) return;
            int first = team == 1 ? 0 : 7;
            Vector2 from = point(3,first), to = point(3,7-first);
            cell = Vector2.Distance(point(0,0), point(1,0));
            direction = Mathf.Sign(to.y - from.y);
            float stride = Mathf.Abs(to.y - from.y) / 7;
            int prev = 0;
            float row = 0;
            for (int r = 1; r <= 7; r++)
            {
                int arrival = BattleSimulation.ToTicks(r * SynergyOriginTuning.WaveRowSeconds, rate);
                row = r - 1 + Mathf.Clamp01((float)((elapsed - prev) / Math.Max(1, arrival - prev)));
                if (elapsed < arrival) break;
                prev = arrival;
            }
            float crash = row >= 7 ? Mathf.Max(0, (float)((elapsed - prev) / rate)) : 0;
            float travel = row * stride + stride * 2.5f * (1 - Mathf.Exp(-8 * crash));
            rectTransform.anchoredPosition = new Vector2((from.x + to.x) * .5f, from.y + direction * travel);
            rectTransform.sizeDelta = new Vector2(cell * 8, cell * 12);
            rear = -travel - stride * .58f;
            limit = stride * 7.75f - travel;
            opacity = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.41f, 1.45f, age));
            SetVerticesDirty();
        }

        static float Noise(int i) => Mathf.Repeat(Mathf.Sin(i * 17.13f + .27f) * 1731.51f, 1);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float pixel = cell * 7.6f / Columns;
            float time = age * 12;
            for (int i = 0; i < Columns; i++)
            {
                float x = (i - Columns / 2) * pixel;
                float arch = Mathf.Sin(i * .096f + time) + .55f * Mathf.Sin(i * .22f - time * 1.3f);
                float curl = Mathf.Pow(.5f + .5f * Mathf.Cos(i * .37f + time), 3);
                float crest = Mathf.Round(arch * 1.4f + curl * 2 + Noise(i)) * pixel;
                float lip = crest - (2 + Mathf.Floor(curl * 3 + Noise(i) * 2)) * pixel;
                float trough = lip - cell * (.47f + arch * .075f);
                float foot = trough - cell * (.79f + .14f * Mathf.Cos(i * .15f + time));
                float edge = Mathf.Clamp01(Mathf.Min(i + 1, Columns - i) / 6f);
                float fade = edge * opacity;
                Strip(mesh,x,pixel,foot-cell*1.6f,foot,Deep,Deep,0,.9f*fade);
                Strip(mesh,x,pixel,foot,trough,Deep,Blue,.9f*fade,fade);
                Strip(mesh,x,pixel,trough,lip,Surf,Mint,fade,fade);
                Strip(mesh,x,pixel,lip,crest,Foam,Color.white,fade,fade);
                Strip(mesh,x,pixel,crest,crest+pixel,Mint,Foam,fade,.7f*fade);

                // Broken lines of backwash and bright streaks down the face.
                for (int j=0; j<3; j++)
                {
                    float phase = i * .13f + j * 4 + time;
                    if (Mathf.Sin(phase) + Noise(i+j) < .63f) continue;
                    float y = foot - pixel * Mathf.Round(j * 7 + 2 * Mathf.Cos(phase * .6f));
                    Strip(mesh,x,pixel,y,y+pixel,Surf,Mint,.6f*fade,.8f*fade);
                }
                if (Noise(i+4) > .65f)
                    Strip(mesh,x,pixel,lip - pixel*(3+Noise(i)*12),lip,Mint,Foam,0,.8f*fade);
                if (i%2 != 0) continue;
                float t = Mathf.Repeat(age*3.6f + Noise(i+17),1);
                float spray = crest + pixel * Mathf.Round(4*t*(1-t)*(3+Noise(i+2)*12));
                float size = pixel * (Noise(i) > .7f ? 2 : 1);
                Strip(mesh,x+pixel*Mathf.Round(5*t*arch),size,spray,spray+size,Foam,Color.white,fade,fade);
            }
        }

        void Strip(VertexHelper mesh,float x,float w,float lo,float hi,Color bottom,Color top,float a,float b)
        {
            float y0 = Mathf.Max(rear,lo), y1 = Mathf.Min(limit,hi);
            if (y0 >= y1) return;
            bottom.a *= a;
            top.a *= b;
            Color c0 = Color.Lerp(bottom,top,(y0-lo)/(hi-lo));
            Color c1 = Color.Lerp(bottom,top,(y1-lo)/(hi-lo));
            int n = mesh.currentVertCount;
            mesh.AddVert(new Vector2(x,y0*direction),c0,Vector2.zero);
            mesh.AddVert(new Vector2(x,y1*direction),c1,Vector2.zero);
            mesh.AddVert(new Vector2(x+w,y1*direction),c1,Vector2.zero);
            mesh.AddVert(new Vector2(x+w,y0*direction),c0,Vector2.zero);
            mesh.AddTriangle(n,n+1,n+2);
            mesh.AddTriangle(n,n+2,n+3);
        }
    }
}
