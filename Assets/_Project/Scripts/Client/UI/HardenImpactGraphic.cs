using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class HardenImpactGraphic : MaskableGraphic
    {
        private Vector2 direction;
        private int frame=-1;

        internal void Show(Vector2 origin, Vector2 towards, float age)
        {
            enabled=age>=0 && age<.24f;
            if(!enabled) return;
            rectTransform.anchoredPosition=origin+Vector2.up*15;
            var step=(int)(age*30);
            if(step==frame && step!=0) return;
            frame=step;
            direction=(towards-origin).normalized;
            if(direction==Vector2.zero) direction=Vector2.up;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var side=new Vector2(-direction.y,direction.x);
            void Diamond(Vector2 center, Vector2 axis, Vector2 across, Color32 tint)
            {
                int k=mesh.currentVertCount;
                mesh.AddVert(center-axis,tint,Vector2.zero);
                mesh.AddVert(center+across,tint,Vector2.zero);
                mesh.AddVert(center+axis,tint,Vector2.zero);
                mesh.AddVert(center-across,tint,Vector2.zero);
                mesh.AddTriangle(k,k+1,k+2);
                mesh.AddTriangle(k,k+2,k+3);
            }
            var impact=direction*14;
            if(frame<3)
            {
                Diamond(impact,side*(14-frame*4),direction*3,Color.white);
                Diamond(impact,direction*(10-frame*3),side*2,Color.white);
            }
            for(int i=-1;i<=1;i++)
            {
                var ray=(direction+side*(i*.67f)).normalized;
                var center=impact+ray*(4+frame*(i==0?5:3));
                Diamond(center,ray*5,new Vector2(-ray.y,ray.x)*2,new Color32(121,226,255,(byte)(255-31*frame)));
                Diamond(center+ray,ray*3,new Vector2(-ray.y,ray.x),new Color32(255,255,255,(byte)(255-31*frame)));
            }
        }
    }
}
