using UnityEngine;

namespace PokeChess.Client.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BoardObjectIconGraphic : UnityEngine.UI.MaskableGraphic
    {
        public BoardObjectWindow Window;
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();
            Box(mesh,3,1,18,3,new Color(0,0,0,.25f));
            if(Window==BoardObjectWindow.Inventory) Bag(mesh);
            else if(Window==BoardObjectWindow.Synergies) Codex(mesh);
            else Medal(mesh);
        }
        private void Bag(UnityEngine.UI.VertexHelper m)
        {
            var edge=new Color32(59,35,27,255);var leather=new Color32(143,91,50,255);
            Box(m,8,19,9,4,edge);Box(m,10,20,5,2,new Color32(205,151,86,255));
            Box(m,4,3,16,17,edge);Box(m,3,6,18,11,edge);Box(m,5,4,14,15,leather);
            Box(m,2,6,4,9,edge);Box(m,3,7,2,7,leather);Box(m,18,6,4,9,edge);Box(m,19,7,2,7,leather);
            Box(m,5,14,14,5,new Color32(177,119,65,255));Box(m,6,17,11,1,new Color32(217,162,94,255));
            Box(m,6,5,12,7,edge);Box(m,7,6,10,5,new Color32(164,111,62,255));
            Box(m,10,12,5,4,edge);Box(m,11,13,3,2,new Color32(238,195,106,255));
            Box(m,11,7,3,2,new Color32(219,175,95,255));
        }
        private void Codex(UnityEngine.UI.VertexHelper m)
        {
            var edge=new Color32(73,39,45,255);var red=new Color32(211,74,78,255);
            Box(m,2,3,20,18,edge);Box(m,3,4,9,16,red);Box(m,13,4,8,15,new Color32(177,54,65,255));
            Box(m,12,5,1,14,new Color32(246,153,117,255));Box(m,4,18,7,1,new Color32(255,171,159,255));
            Box(m,4,8,7,7,edge);Box(m,5,9,5,5,new Color32(100,193,199,255));Box(m,6,12,3,1,new Color32(194,242,232,255));
            Box(m,5,16,2,2,new Color32(98,199,242,255));Box(m,5,17,1,1,Color.white);
            Box(m,15,13,4,3,edge);Box(m,15,14,4,1,new Color32(148,203,212,255));
            for(int x=0;x<3;x++)for(int y=0;y<3;y++)Box(m,14+x*2,6+y*2,1,1,new Color32(235,219,189,255));
            Box(m,5,5,2,2,edge);Box(m,8,5,2,2,new Color32(228,183,115,255));
        }
        private void Medal(UnityEngine.UI.VertexHelper m)
        {
            var edge=new Color32(34,44,64,255);var silver=new Color32(157,183,201,255);
            Box(m,6,2,5,9,edge);Box(m,13,2,5,9,edge);
            Box(m,7,3,3,8,new Color32(58,108,158,255));Box(m,14,3,3,8,new Color32(58,108,158,255));
            Box(m,8,7,8,16,edge);Box(m,4,11,16,8,edge);Box(m,5,8,14,14,edge);
            Box(m,8,8,8,14,silver);Box(m,5,11,14,8,silver);Box(m,6,9,12,12,silver);
            Box(m,8,10,8,10,new Color32(36,57,84,255));Box(m,7,12,10,6,new Color32(36,57,84,255));
            Box(m,7,20,9,1,new Color32(230,244,250,255));Box(m,5,13,1,5,new Color32(230,244,250,255));
            var star=new[]{"....##....","....##....","...####...","##########",".########.","..######..","..######..","..##..##..",".##....##."};
            for(int y=0;y<star.Length;y++)for(int x=0;x<star[y].Length;x++)
                if(star[y][x]=='#')Box(m,7+x,18-y,1,1,y<4?new Color32(255,239,162,255):new Color32(235,188,79,255));
        }
        private void Box(UnityEngine.UI.VertexHelper mesh,float x,float y,float width,float height,Color fill)
        {
            var r=rectTransform.rect;
            float px=r.width/24,py=r.height/24;
            x=r.xMin+x*px;y=r.yMin+y*py;width*=px;height*=py;
            int i=mesh.currentVertCount;
            mesh.AddVert(new Vector2(x,y),fill*color,Vector2.zero);mesh.AddVert(new Vector2(x,y+height),fill*color,Vector2.zero);
            mesh.AddVert(new Vector2(x+width,y+height),fill*color,Vector2.zero);mesh.AddVert(new Vector2(x+width,y),fill*color,Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i+2,i+3,i);
        }
    }
}
