using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using PokeChess.Core.Battle;
using PokeChess.Core.Board;
using PokeChess.Core.Pokemon;
using PokeChess.Core.Match;
namespace PokeChess.Client.UI
{
    public sealed class EarthVisuals : ScriptableObject
    {
        public Sprite[] idle,spawn,end,range,guard,shieldEnter,shieldHold,shieldHit,shieldBreak,shieldExpire;
        // Keep the tile center as the depth and input reference while lifting the artwork.
        internal const float RockScale = 1.5f;
        internal const double GuardDuration = .3;
        internal const double GuardRepeatInterval = .4;
        internal static readonly Vector2 RockPivot = new Vector2(.5f, .15f);

        internal static UnityEngine.UI.Image Create(Transform root,string name) {
            var image=new GameObject("Earth_"+name,typeof(RectTransform),typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
            image.transform.SetParent(root,false);image.raycastTarget=false;image.enabled=false;return image;
        }
        internal static bool Draw(UnityEngine.UI.Image image,Sprite[] frames,double age,bool loop=false) {
            int index=(int)Math.Floor(age*12);
            image.enabled=frames!=null&&frames.Length>0&&index>=0&&(loop||index<frames.Length);
            if(image.enabled)image.sprite=frames[index%frames.Length];
            return image.enabled;
        }
        internal static void Release(UnityEngine.Object item){if(Application.isPlaying)UnityEngine.Object.Destroy(item);else UnityEngine.Object.DestroyImmediate(item);}
        internal static IEnumerable<BoardPosition> Cells(BoardPosition tile,bool preparation=false) {
            return HexCoordinates.Neighbors(HexCoordinates.ToAxial(tile))
                .Select(a=>HexCoordinates.TryToOffset(a,out var p)?(BoardPosition?)p:null)
                .Where(p=>p.HasValue&&(preparation?HexBoardBounds.Preparation:HexBoardBounds.Combat).Contains(p.Value)).Select(p=>p.Value);
        }
    }
    internal sealed class EarthBattleVisuals
    {
        private sealed class Tile {
            public UnityEngine.UI.Image Rock;
            public long Ended=long.MinValue;
        }
        private sealed class ShieldFx
        {
            public UnityEngine.UI.Image Image;
            public string Clip;
            public long Tick, End;
            public bool WasActive;
            public long HitTick = long.MinValue;
            public double HitTime = double.NegativeInfinity;
        }
        private sealed class UnitFx
        {
            public ShieldFx FirstShield;
            public UnityEngine.UI.Image Guard;
            public long GuardTick = long.MinValue;
            public double GuardTime = double.NegativeInfinity;
        }
        private readonly Dictionary<(int team,int column,int row),Tile> tiles=new Dictionary<(int,int,int),Tile>();
        private readonly Dictionary<(int team,int column,int row),UnityEngine.UI.Image> ranges=new Dictionary<(int,int,int),UnityEngine.UI.Image>();
        private readonly Dictionary<string,UnitFx> effects=new Dictionary<string,UnitFx>(StringComparer.Ordinal);
        private EarthVisuals art;

        public IEnumerable<RectTransform> VisibleRocks => tiles.Values
            .Where(tile => tile.Rock.enabled).Select(tile => tile.Rock.rectTransform);
        public IEnumerable<RectTransform> VisibleRanges => ranges.Values
            .Where(image => image.enabled).Select(image => image.rectTransform);
        private UnitFx Unit(string id) {
            if(!effects.TryGetValue(id,out var fx))effects[id]=fx=new UnitFx();
            return fx;
        }
        private Tile Rock(Transform root,(int,int,int) key) {
            if (!tiles.TryGetValue(key, out var tile))
            {
                var rock = EarthVisuals.Create(root, "Rock");
                rock.rectTransform.pivot = EarthVisuals.RockPivot;
                rock.transform.SetAsFirstSibling();
                tile = new Tile { Rock = rock };
                tiles.Add(key, tile);
            }
            return tile;
        }
        public void GuardSignal(Transform root, string source, string target, long tick, bool fortress)
        {
            if (target == null) return;
            var fx = Unit(target);
            if (tick <= fx.GuardTick) return;
            fx.GuardTick = tick;
            fx.Guard ??= EarthVisuals.Create(root, "RangedGuard");
            // Rendering uses battle time so playback and live combat share the same throttle.
        }

        private static ShieldFx ShieldLayer(Transform root, UnitFx unit)
        {
            return unit.FirstShield ??= new ShieldFx { Image = EarthVisuals.Create(root, "Shield") };
        }

        public void ShieldSignal(Transform root, string target, string group, string kind, float remaining, long tick)
        {
            if (target == null) return;
            string clip = kind == "Applied" || kind == "Replaced" ? "enter"
                : kind == "Absorbed" && remaining <= 0 ? "break"
                : kind == "Expired" || kind == "Removed" ? "expire" : null;
            var layer = ShieldLayer(root, Unit(target));
            if (kind == "Absorbed" && remaining > 0)
            {
                layer.HitTick = Math.Max(layer.HitTick, tick);
                return;
            }
            if (clip == null) return;
            if (tick < layer.Tick) return;
            layer.Tick = tick;
            // Initial Earth shields were already previewed during preparation.
            layer.Clip = clip == "enter" && group == SynergyTraits.Earth && tick == 0 ? "hold" : clip;
        }

        private void RenderShield(Transform root, UnitFx unitFx, SkillVisualUnit unit, double tick, int rate, float width)
        {
            string group = SynergyTraits.Earth;
            var shield = Array.Find(unit.Shields ?? Array.Empty<CombatShieldView>(),
                value => value.group == group && value.remaining > 0 && value.endTick > tick);
            var layer = unitFx.FirstShield;
            if (layer == null && shield == null) return;
            layer ??= ShieldLayer(root, unitFx);

            if (shield != null)
            {
                layer.End = shield.endTick;
                if (!layer.WasActive && layer.Clip != "enter")
                {
                    layer.Clip = "hold";
                    layer.Tick = (long)tick;
                }
                layer.WasActive = true;
            }
            else if (layer.WasActive)
            {
                if (layer.Clip == "hold" || layer.Clip == "enter")
                {
                    layer.Clip = tick >= layer.End ? "expire" : "break";
                    layer.Tick = (long)tick;
                }
                layer.WasActive = false;
            }

            double age = (tick - layer.Tick) / rate;
            double enterDuration = .3;
            bool hold = shield != null && (layer.Clip == "hold" || layer.Clip == "enter" && age >= enterDuration);
            var frames = hold ? art.shieldHold : layer.Clip switch
            {
                "enter" => art.shieldEnter,
                "break" => art.shieldBreak,
                "expire" => art.shieldExpire,
                _ => null
            };
            if (hold && layer.Clip == "enter") age -= enterDuration;
            double hitTime = (double)layer.HitTick / rate;
            if (shield != null && hitTime >= layer.HitTime + .25)
                layer.HitTime = hitTime;
            bool hit = hold && tick / rate - layer.HitTime >= 0 && tick / rate - layer.HitTime < .2
                && art.shieldHit != null && art.shieldHit.Length > 0;
            if (hit) { frames = art.shieldHit; age = tick / rate - layer.HitTime; }
            double duration = hit ? .2 : hold ? (frames?.Length ?? 0) / 12d
                : layer.Clip == "enter" ? enterDuration : layer.Clip == "break" ? .35 : .4;
            double frameAge = duration > 0 ? age * (frames?.Length ?? 0) / (12d * duration) : -1;
            EarthVisuals.Draw(layer.Image, frames, frameAge, hold && !hit);
            layer.Image.color = Color.white;
            layer.Image.rectTransform.sizeDelta = Vector2.one * width * 1.2f;
            layer.Image.rectTransform.anchoredPosition = unit.Position + Vector2.up * width * .25f;
            CombatDepthAnchor.SetGround(layer.Image.rectTransform, unit.GroundPosition);
            layer.Image.rectTransform.localRotation = Quaternion.identity;
            layer.Image.transform.SetAsLastSibling();
        }

        private static void Hide(UnitFx fx)
        {
            if (fx.FirstShield != null) fx.FirstShield.Image.enabled = false;
            if (fx.Guard != null) fx.Guard.enabled = false;
        }

        public void Render(Transform root,SkillVisualUnit[] units,IEnumerable<(int team,int column,int row)> rocks,bool complete,double tick,int rate,Func<int,int,Vector2> point)
        {
            if(point==null)return;if(art==null)art=Resources.Load<EarthVisuals>("EarthVisuals");if(art==null)return;
            rate=Math.Max(1,rate);float width=Vector2.Distance(point(0,0),point(1,0));
            var active=new HashSet<(int team,int column,int row)>(complete?Array.Empty<(int,int,int)>():rocks);
            foreach(var key in active) Rock(root,key);
            foreach(var entry in tiles) {
                var key=entry.Key;var tile=entry.Value;
                if(!active.Contains(key)&&tile.Ended==long.MinValue){tile.Ended=(long)tick;}
                Vector2 position=point(key.column,key.row);
                if(tile.Ended!=long.MinValue)tile.Rock.enabled=false;
                else EarthVisuals.Draw(tile.Rock,art.idle,0,true);
                tile.Rock.rectTransform.anchoredPosition=position;tile.Rock.rectTransform.sizeDelta=Vector2.one*width*EarthVisuals.RockScale;
            }
            var covered=new HashSet<(int team,int column,int row)>(active.SelectMany(r=>EarthVisuals.Cells(new BoardPosition(r.column,r.row)).Select(p=>(r.team,p.Column,p.Row))));
            foreach(var stale in ranges.Where(p=>!covered.Contains(p.Key)))stale.Value.enabled=false;
            foreach(var cell in covered) {
                if(!ranges.TryGetValue(cell,out var image))ranges[cell]=image=EarthRangeGraphic.Create(root,"Range");
                EarthVisuals.Draw(image,art.range,tick/rate,true);
                ((EarthRangeGraphic)image).Place(root,cell.column,cell.row,point(cell.column,cell.row),new Vector2(width,Mathf.Abs(point(0,1).y-point(0,0).y)*4/3));
            }
            foreach (var missing in effects.Where(entry => !units.Any(unit => unit.Id == entry.Key)))
                Hide(missing.Value);

            foreach (var unit in units)
            {
                if (!unit.Alive || complete)
                {
                    if (effects.TryGetValue(unit.Id, out var hidden)) Hide(hidden);
                    continue;
                }
                if (!effects.TryGetValue(unit.Id, out var fx))
                {
                    if (unit.Shields == null || !unit.Shields.Any(shield =>
                        shield.group == SynergyTraits.Earth)) continue;
                    fx = Unit(unit.Id);
                }
                RenderShield(root, fx, unit, tick, rate, width);
                if (fx.Guard == null) continue;

                double signalTime = (double)fx.GuardTick / rate;
                if (signalTime >= fx.GuardTime + EarthVisuals.GuardRepeatInterval)
                    fx.GuardTime = signalTime;
                double guardAge = tick / rate - fx.GuardTime;
                double clipAge = art.guard == null || art.guard.Length == 0 ? -1
                    : guardAge * art.guard.Length / (12d * EarthVisuals.GuardDuration);
                EarthVisuals.Draw(fx.Guard, art.guard, clipAge);
                fx.Guard.color = Color.white;
                fx.Guard.rectTransform.sizeDelta = Vector2.one * width;
                fx.Guard.rectTransform.anchoredPosition = unit.Position + Vector2.up * width * .25f;
                CombatDepthAnchor.SetGround(fx.Guard.rectTransform, unit.GroundPosition);
                fx.Guard.rectTransform.localRotation = Quaternion.identity;
                fx.Guard.transform.SetAsLastSibling();
            }
        }
        public void Clear() {
            foreach(var tile in tiles.Values){EarthVisuals.Release(tile.Rock.gameObject);}
            foreach(var image in ranges.Values)EarthVisuals.Release(image.gameObject);
            foreach (var fx in effects.Values)
            {
                if (fx.FirstShield != null) EarthVisuals.Release(fx.FirstShield.Image.gameObject);
                if (fx.Guard != null) EarthVisuals.Release(fx.Guard.gameObject);
            }
            tiles.Clear();ranges.Clear();effects.Clear();
        }
    }
    public sealed class EarthRockEndView : MonoBehaviour
    {
        private UnityEngine.UI.Image image;private Sprite[] frames;private double started;private Action completed;
        public void Initialize(UnityEngine.UI.Image target,Sprite[] sprites,double age,Action onCompleted=null) {
            image=target;frames=sprites;completed=onCompleted;started=Time.unscaledTimeAsDouble-age;Update();
        }
        private void Update() {
            if(image!=null&&!EarthVisuals.Draw(image,frames,Time.unscaledTimeAsDouble-started)) {
                var callback=completed;completed=null;callback?.Invoke();Destroy(gameObject);
            }
        }
    }
    internal sealed class EarthPreparationVisuals
    {
        private readonly Dictionary<BoardPosition,UnityEngine.UI.Image> rocks=new Dictionary<BoardPosition,UnityEngine.UI.Image>();
        private readonly Dictionary<BoardPosition,UnityEngine.UI.Image> inputs = new Dictionary<BoardPosition,UnityEngine.UI.Image>();
        private readonly Dictionary<BoardPosition,double> revealTimes = new Dictionary<BoardPosition,double>();
        public void ClearReveals() => revealTimes.Clear();
        public void DelayReveal(BoardPosition tile, double duration)
        {
            revealTimes[tile] = Time.unscaledTimeAsDouble + duration;
            if (rocks.TryGetValue(tile, out var image)) image.enabled = false;
            if (inputs.TryGetValue(tile, out var input)) input.enabled = false;
        }

        private readonly Dictionary<BoardPosition,UnityEngine.UI.Image> ranges=new Dictionary<BoardPosition,UnityEngine.UI.Image>();
        private EarthVisuals art;

        public void SetDraggedRock(int slot, bool dragging, bool editable)
        {
            foreach (var entry in inputs)
            {
                if (entry.Value.GetComponent<EarthRockDragToken>().Slot != slot) continue;
                rocks[entry.Key].color = dragging ? new Color(1,1,1,.35f) : Color.white;
                entry.Value.raycastTarget = editable && !dragging;
            }
        }

        public IEnumerable<RectTransform> VisibleRocks => rocks.Values
            .Where(rock => rock.enabled).Select(rock => rock.rectTransform);

        public void Render(Transform root,IEnumerable<BoardPosition> selected,Func<BoardPosition,Vector2> point,float width,PlacementSandboxView view,bool editable)
        {
            if(art==null)art=Resources.Load<EarthVisuals>("EarthVisuals");if(art==null)return;
            var ordered=selected.Where(HexBoardBounds.Preparation.Contains).Distinct().ToArray();
            var active=new HashSet<BoardPosition>(ordered);
            foreach(var stale in revealTimes.Keys.Where(tile=>!active.Contains(tile)).ToArray())revealTimes.Remove(stale);
            var covered=new HashSet<BoardPosition>(active.SelectMany(p=>EarthVisuals.Cells(p,true)));
            foreach(var image in rocks.Values)image.enabled=false;foreach(var image in ranges.Values)image.enabled=false;
            foreach(var input in inputs.Values)input.enabled=false;
            foreach(var tile in active) {
                if (!rocks.TryGetValue(tile, out var image))
                {
                    image = EarthVisuals.Create(root, "Preview");
                    image.rectTransform.pivot = EarthVisuals.RockPivot;
                    rocks.Add(tile, image);
                }
                EarthVisuals.Draw(image,art.idle,revealTimes.TryGetValue(tile,out var revealAt)&&Time.unscaledTimeAsDouble<revealAt?-1:0,true);image.color=Color.white;
                // Match the unit's ground-level input rectangle; artwork never receives pointer input.
                if (!inputs.TryGetValue(tile, out var input))
                {
                    input = EarthVisuals.Create(root, "RockGroundInput");
                    input.color = Color.clear;
                    input.gameObject.AddComponent<EarthRockDragToken>();
                    inputs.Add(tile, input);
                }
                var token=input.GetComponent<EarthRockDragToken>();
                token.View=view;token.Slot=Array.IndexOf(ordered,tile);
                input.enabled=image.enabled;
                input.raycastTarget=editable&&!view.IsDraggingRock(token.Slot);
                input.rectTransform.pivot=new Vector2(.5f,.5f);
                input.rectTransform.sizeDelta=new Vector2(60,44);
                input.rectTransform.anchoredPosition=point(tile);
                input.transform.SetAsLastSibling();
                image.raycastTarget=false;
                image.color=view.IsDraggingRock(token.Slot)?new Color(1,1,1,.35f):Color.white;
                image.rectTransform.sizeDelta=Vector2.one*width*EarthVisuals.RockScale;image.rectTransform.anchoredPosition=point(tile);
            }
            foreach(var tile in covered) {
                if(!ranges.TryGetValue(tile,out var image))ranges[tile]=image=EarthRangeGraphic.Create(root,"PreviewRange");
                EarthVisuals.Draw(image,art.range,Time.unscaledTimeAsDouble,true);
                ((EarthRangeGraphic)image).Place(root,tile.Column,tile.Row,point(tile),new Vector2(width,width*86/74));
            }
        }
    }
    public sealed partial class PlacementSandboxView
    {
        private readonly EarthPreparationVisuals earthPreparation=new EarthPreparationVisuals();
        private BoardPosition[] earthPreviewTiles = Array.Empty<BoardPosition>();
        private int earthPreviewTier;
        private void RenderEarthPreparation(IEnumerable<BoardPosition> tiles, int tier) {
            earthPreviewTiles = tiles.ToArray();
            earthPreviewTier = tier;
            if(IsEarthRockDragging && !CanContinueSpecialDrag)CancelEarthRockDrag();
            Vector2 a=FindSlot(PokeChess.Core.Pokemon.UnitPlacement.OnBoard(new BoardPosition(0,0))).Rect.anchoredPosition;
            Vector2 b=FindSlot(PokeChess.Core.Pokemon.UnitPlacement.OnBoard(new BoardPosition(1,0))).Rect.anchoredPosition;
            earthPreparation.Render(canvasRect,tiles,p=>FindSlot(PokeChess.Core.Pokemon.UnitPlacement.OnBoard(p)).Rect.anchoredPosition,Vector2.Distance(a,b),this,CanMoveSynergyPlacement);
        }
    }

}
