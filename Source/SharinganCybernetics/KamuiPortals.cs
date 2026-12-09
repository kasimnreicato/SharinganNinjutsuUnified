using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace SharinganCybernetics
{
    public sealed class KamuiPortalLink : IExposable
    {
        public Pawn caster;
        public Thing_KamuiPortal outside, inside;
        public int lastChargeTick;
        internal static float Cost(int ticks) => Math.Max(0, ticks) * (100f / 60000f);
        internal float Due(int ticks) => OcularPowerUtility.CostFor(caster, Cost(ticks));
        internal bool EndpointsExist => outside?.Spawned == true && inside?.Spawned == true;
        internal bool OwnerValid => caster != null && !caster.Dead && KamuiDimensionUtility.HasKamui(caster) && OcularPowerUtility.PaymentComp(caster) != null;
        internal bool CanSustain(int now) => EndpointsExist && OwnerValid && OcularPowerUtility.PaymentComp(caster).Power + .00001f >= Due(now - lastChargeTick);
        internal bool Pay(int now)
        {
            if (!OwnerValid) return false;
            var pool = OcularPowerUtility.PaymentComp(caster);
            float due = Due(now - lastChargeTick);
            float paid = pool.Spend(due);
            lastChargeTick = now;
            return paid + .00001f >= due;
        }
        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster");
            Scribe_References.Look(ref outside, "outside");
            Scribe_References.Look(ref inside, "inside");
            Scribe_Values.Look(ref lastChargeTick, "lastChargeTick", 0);
        }
    }

    public sealed class GameComponent_KamuiPortals : GameComponent
    {
        private List<KamuiPortalLink> links = new List<KamuiPortalLink>();
        internal static GameComponent_KamuiPortals Instance => (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_KamuiPortals>(Current.Game));
        private static int Now => Find.TickManager.TicksGame;
        public GameComponent_KamuiPortals(Game game) { }
        internal KamuiPortalLink For(Pawn caster) => links.FirstOrDefault(l => l.caster == caster);
        internal KamuiPortalLink For(Thing_KamuiPortal portal) => links.FirstOrDefault(l => l.outside == portal || l.inside == portal);
        internal const float PlacementRange = 24.9f;
        internal static bool CanPlace(Pawn caster, IntVec3 cell) => caster?.Spawned == true && cell.InBounds(caster.Map) &&
            caster.Position.DistanceTo(cell) <= PlacementRange && cell.Standable(caster.Map) && cell.GetEdifice(caster.Map) == null &&
            !cell.GetThingList(caster.Map).Any(t => t is Pawn || t is Thing_KamuiPortal);
        internal bool Toggle(Pawn caster, IntVec3 chosenCell)
        {
            var current = For(caster);
            if (current != null) { Close(current); return true; }
            if (!CanPlace(caster,chosenCell) || caster.Dead || caster.Downed || caster.InMentalState || !KamuiDimensionUtility.HasKamui(caster) ||
                OcularPowerUtility.PaymentComp(caster)?.Power < OcularPowerUtility.CostFor(caster, KamuiPortalLink.Cost(60)) || OcularPowerUtility.PaymentComp(caster) == null) return false;
            Map outside = null, inside = null;
            IntVec3 outerCell = IntVec3.Invalid;
            if (KamuiDimensionUtility.IsDimension(caster.Map))
            {
                inside = caster.Map;
                if (KamuiDimensionUtility.Registry?.Destination(caster, out outside, out outerCell) != true) return false;
            }
            else
            {
                outside = caster.Map; outerCell = caster.Position;
                try { inside = KamuiDimensionUtility.Registry?.GetOrCreate(outside); }
                catch (Exception error) { Log.Error("[Kamui] Portal map creation failed: " + error); return false; }
            }
            if (inside == null || outside == null || !Find.Maps.Contains(outside)) return false;
            var def = DefDatabase<ThingDef>.GetNamed("SC_KamuiPortalGate");
            var outer = (Thing_KamuiPortal)ThingMaker.MakeThing(def);
            var inner = (Thing_KamuiPortal)ThingMaker.MakeThing(def);
            IntVec3 a, b;
            if (KamuiDimensionUtility.IsDimension(caster.Map))
            {
                b = chosenCell;
                if (!KamuiDimensionUtility.FindCell(outer,outside,outerCell,out a)) return false;
            }
            else
            {
                a = chosenCell;
                if (!KamuiDimensionUtility.FindCell(inner,inside,KamuiDimensionUtility.Arrival(inside,true),out b)) return false;
            }
            var link = new KamuiPortalLink { caster = caster, outside = outer, inside = inner, lastChargeTick = Now };
            outer.caster = inner.caster = caster; outer.partner = inner; inner.partner = outer;
            outer.bornTick = inner.bornTick = Now;
            try
            {
                GenSpawn.Spawn(outer, a, outside);
                GenSpawn.Spawn(inner, b, inside);
                if (!outer.Spawned || !inner.Spawned) throw new InvalidOperationException("Portal endpoint did not spawn.");
                links.Add(link); return true;
            }
            catch (Exception error)
            {
                if (!outer.Destroyed) outer.Destroy(DestroyMode.Vanish);
                if (!inner.Destroyed) inner.Destroy(DestroyMode.Vanish);
                Log.Error("[Kamui] Opening failed without moving occupants: " + error); return false;
            }
        }
        internal void Close(KamuiPortalLink link)
        {
            if (link == null || !links.Remove(link)) return;
            // Settle even a manually closed interval shorter than sixty ticks.
            link.Pay(Now);
            link.outside?.ClearVisual(); link.inside?.ClearVisual();
            if (link.outside != null && !link.outside.Destroyed) link.outside.Destroy(DestroyMode.Vanish);
            if (link.inside != null && !link.inside.Destroyed) link.inside.Destroy(DestroyMode.Vanish);
        }
        internal void CloseForMap(Map map)
        { foreach (var link in links.Where(l => l.outside?.MapHeld == map || l.inside?.MapHeld == map).ToList()) Close(link); }
        internal void MoveInsideEndpoints(Map map, IntVec3 cell)
        { foreach (var link in links.Where(l => l.inside?.Map == map).ToList()) KamuiDimensionUtility.TryMove(link.inside, map, cell); }
        internal bool Transfer(Thing_KamuiPortal gate, Pawn pawn)
        {
            var link = For(gate);
            if (link == null || !gate.CanUse(pawn) || !link.CanSustain(Now)) return false;
            if (!link.Pay(Now)) { Close(link); return false; }
            Map source = pawn.Map, destination = gate.GetOtherMap(); IntVec3 origin = pawn.Position;
            bool drafted = pawn.Drafted;
            var visualOrigin = KamuiCastVisuals.CaptureCenter(pawn);
            if (!KamuiDimensionUtility.TryMove(pawn, destination, gate.GetDestinationLocation())) return false;
            KamuiCastVisuals.Transfer(pawn,source,visualOrigin);
            KamuiDimensionUtility.Registry?.PortalTransit(pawn, source, origin);
            if (pawn.drafter != null && drafted && !pawn.Drafted) pawn.drafter.Drafted = true;
            gate.flashUntil = gate.partner.flashUntil = Now + 35;
            return true;
        }
        internal int CleanupOrphans(IEnumerable<Thing_KamuiPortal> candidates)
        {
            int removed = 0;
            foreach (var gate in candidates.Where(g => g != null && g.Spawned && For(g) == null).Distinct().ToList())
            {
                gate.Destroy(DestroyMode.Vanish);
                if (gate.Destroyed) removed++;
            }
            return removed;
        }
        public override void GameComponentTick()
        {
            int now = Now;
            if (now % 120 == 0)
            {
                var def = DefDatabase<ThingDef>.GetNamedSilentFail("SC_KamuiPortalGate");
                if (def != null) CleanupOrphans(Find.Maps.SelectMany(m => m.listerThings?.ThingsOfDef(def)?.OfType<Thing_KamuiPortal>() ?? Enumerable.Empty<Thing_KamuiPortal>()));
            }
            foreach (var link in links.ToList())
            {
                if (!link.EndpointsExist || !link.OwnerValid) { Close(link); continue; }
                if (now < link.lastChargeTick) link.lastChargeTick = now;
                if (now - link.lastChargeTick >= 60 && !link.Pay(now)) Close(link);
            }
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref links, "kamuiPortalLinks", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) links = (links ?? new List<KamuiPortalLink>()).Where(l => l != null).ToList();
        }
    }

    public sealed class Thing_KamuiPortal : MapPortal
    {
        public Pawn caster;
        public Thing_KamuiPortal partner;
        public int bornTick, flashUntil;
        private KamuiPortalVisual visual;
        private bool closed;
        internal bool ShouldDraw => !closed && Spawned && !Destroyed && partner?.Spawned == true &&
            GameComponent_KamuiPortals.Instance?.For(this)?.CanSustain(Find.TickManager.TicksGame) == true;
        internal void ClearVisual() { closed = true; visual?.Clear(); visual = null; }
        public override string EnterString => NinjutsuSystem.NinjaLocalization.T("SC_KamuiEnterPortal");
        public override bool IsEnterable(out string reason)
        {
            bool open = GameComponent_KamuiPortals.Instance?.For(this)?.CanSustain(Find.TickManager.TicksGame) == true;
            reason = open ? null : NinjutsuSystem.NinjaLocalization.T("SC_KamuiPortalClosed"); return open;
        }
        internal bool CanUse(Pawn pawn) => IsEnterable(out _) && pawn?.Spawned == true && pawn.Map == Map && !pawn.Dead && !pawn.Downed &&
            !pawn.InMentalState && !pawn.IsPrisoner && pawn.Faction != null && pawn.Faction == caster?.Faction;
        public override Map GetOtherMap() => partner?.Map;
        public override IntVec3 GetDestinationLocation() => partner?.Position ?? IntVec3.Invalid;
        public override void OnEntered(Pawn pawn) { } // Native jobs are redirected to the checked transfer below.
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        { if (!ShouldDraw) { visual?.Clear(); visual = null; return; }
          if (visual == null) visual = new KamuiPortalVisual(); visual.Draw(drawLoc, Find.TickManager.TicksGame, bornTick, flashUntil); }
        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        { visual?.Clear(); visual = null; base.DeSpawn(mode); }
        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            ClearVisual();
            GameComponent_KamuiPortals.Instance?.Close(GameComponent_KamuiPortals.Instance.For(this));
            if (!Destroyed) base.Destroy(mode);
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref caster, "kamuiCaster");
            Scribe_References.Look(ref partner, "kamuiPartner");
            Scribe_Values.Look(ref bornTick, "kamuiBornTick", 0);
        }
        public override string GetInspectString() => NinjutsuSystem.NinjaLocalization.T("SC_KamuiPortalInspect", caster?.LabelShort ?? "?", OcularPowerUtility.PaymentComp(caster)?.Power ?? 0f);
        public override IEnumerable<Gizmo> GetGizmos()
        {
            if (caster?.Faction != Faction.OfPlayer || !IsEnterable(out _)) yield break;
            yield return new Command_Action
            {
                defaultLabel = EnterString, defaultDesc = NinjutsuSystem.NinjaLocalization.T("SC_KamuiPortalEnterDesc"),
                icon = ContentFinder<Texture2D>.Get("UI/Abilities/Mangekyo"),
                action = () =>
                {
                    var options = Map.mapPawns.AllPawnsSpawned.Where(p => p.IsColonist && CanUse(p) && p.CanReach(this, PathEndMode.Touch, Danger.Deadly))
                        .Select(p => new FloatMenuOption(p.LabelShort, () => p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.EnterPortal, this)))).ToList();
                    if (options.Count > 0) Find.WindowStack.Add(new FloatMenu(options));
                }
            };
            yield return new Command_Action
            {
                defaultLabel = NinjutsuSystem.NinjaLocalization.T("SC_KamuiViewOtherGate"), defaultDesc = NinjutsuSystem.NinjaLocalization.T("SC_KamuiViewOtherGate"),
                icon = ContentFinder<Texture2D>.Get("UI/Abilities/Mangekyo"), action = () => { if (partner?.Spawned == true) CameraJumper.TryJumpAndSelect(partner); }
            };
            yield return new Command_Action
            {
                defaultLabel = NinjutsuSystem.NinjaLocalization.T("SC_KamuiClosePortal"), defaultDesc = NinjutsuSystem.NinjaLocalization.T("SC_KamuiClosePortalDesc"),
                icon = ContentFinder<Texture2D>.Get("UI/Designators/Cancel"), action = () => { KamuiCastVisuals.Eye(caster); GameComponent_KamuiPortals.Instance?.Close(GameComponent_KamuiPortals.Instance.For(this)); }
            };
        }
    }

    public sealed class CompProperties_KamuiPortal : CompProperties_AbilityEffect
    { public CompProperties_KamuiPortal() => compClass = typeof(CompAbilityEffect_KamuiPortal); }
    public sealed class CompAbilityEffect_KamuiPortal : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason)
        {
            Pawn caster = parent.pawn;
            if (GameComponent_KamuiPortals.Instance?.For(caster) != null) { reason = null; return false; }
            if (!KamuiDimensionUtility.HasKamui(caster)) { reason = NinjutsuSystem.NinjaLocalization.T("SC_KamuiRequiresEye"); return true; }
            if ((OcularPowerUtility.PaymentComp(caster)?.Power ?? 0f) < OcularPowerUtility.CostFor(caster, KamuiPortalLink.Cost(60)))
            { reason = NinjutsuSystem.NinjaLocalization.T("SC_KamuiPortalNoPower"); return true; }
            reason = null; return false;
        }
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            bool valid = GameComponent_KamuiPortals.Instance?.For(parent.pawn) != null ||
                !target.HasThing && GameComponent_KamuiPortals.CanPlace(parent.pawn,target.Cell);
            if (!valid && throwMessages) Messages.Message(NinjutsuSystem.NinjaLocalization.T("SC_KamuiPortalInvalidPlacement"),MessageTypeDefOf.RejectInput,false);
            return valid;
        }
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            if (Valid(target) && GameComponent_KamuiPortals.Instance?.Toggle(parent.pawn,target.Cell) == true) KamuiCastVisuals.Eye(parent.pawn);
            else Messages.Message(NinjutsuSystem.NinjaLocalization.T("SC_KamuiTransferFailed"), MessageTypeDefOf.RejectInput, false);
        }
    }

    // Native pocket-map exit AI considers every reachable MapPortal, including unusable Kamui gates.
    // Filter before creating a job so a rejected captive cannot issue EnterPortal repeatedly in one tick.
    [HarmonyPatch(typeof(JobGiver_ExitMap), "TryGiveJob")]
    internal static class KamuiPortalExitSelectionPatch
    {
        private static bool Prefix(Pawn pawn,ref Job __result)
        {
            Map map=pawn?.MapHeld;
            if(map==null||!map.IsPocketMap||map.CanEverExit)return true;
            var portals=map.listerThings.ThingsMatching(ThingRequest.ForGroup(ThingRequestGroup.MapPortal));
            if(!portals.Any(t=>t is Thing_KamuiPortal))return true;
            __result=null;
            if(pawn.Downed&&!pawn.Crawling)return false;
            foreach(Thing portal in portals)
            {
                if(portal is Thing_KamuiPortal gate&&!gate.CanUse(pawn))continue;
                if(pawn.CanReach(portal,PathEndMode.Touch,Danger.Deadly))
                {__result=JobMaker.MakeJob(JobDefOf.EnterPortal,portal);break;}
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(JobDriver_EnterPortal), "MakeNewToils")]
    internal static class KamuiPortalEnterJobPatch
    {
        static void Postfix(JobDriver_EnterPortal __instance, ref IEnumerable<Toil> __result)
        { if (__instance.MapPortal is Thing_KamuiPortal gate) __result = Enter(__instance, gate); }
        internal static IEnumerable<Toil> Enter(JobDriver driver, Thing_KamuiPortal gate)
        {
            driver.FailOnDespawnedOrNull(TargetIndex.A);
            driver.FailOn(() => !gate.CanUse(driver.pawn));
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            yield return Toils_General.Wait(45).FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch).WithProgressBarToilDelay(TargetIndex.A);
            Toil enter = ToilMaker.MakeToil("KamuiPortalTransit");
            enter.initAction = () => GameComponent_KamuiPortals.Instance?.Transfer(gate, driver.pawn);
            enter.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return enter;
        }
    }

    // Animated geometry uses a twisting inward spiral rather than a static doorway sprite.
    internal sealed class KamuiPortalVisual
    {
        private Mesh mesh;
        private Material material;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int> triangles = new List<int>();
        private int built = int.MinValue;
        internal static Vector3 Point(float radius, float angle, float phase) => new Vector3(Mathf.Cos(angle + phase * (1.1f + (1f-radius)*2f)) * radius, 0f,
            Mathf.Sin(angle + phase * (1.1f + (1f-radius)*2f)) * radius);
        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            int i = vertices.Count; vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            for (int n = 0; n < 4; n++) colors.Add(color);
            if (Vector3.Cross(b-a,c-a).y < 0f)
            { triangles.Add(i); triangles.Add(i+2); triangles.Add(i+1); triangles.Add(i); triangles.Add(i+3); triangles.Add(i+2); }
            else { triangles.Add(i); triangles.Add(i+1); triangles.Add(i+2); triangles.Add(i); triangles.Add(i+2); triangles.Add(i+3); }
        }
        internal const float Radius = .49f;
        internal static float Size(int now, int born, int flash)
        {
            // An opening grows from a visible pinpoint to one tile, never overshooting.
            float age = Mathf.Clamp01(((float)now - born) / 75f);
            float size = Mathf.Lerp(.035f, 1f, Mathf.SmoothStep(0f, 1f, age));
            if (now < flash) size *= 1f - .08f * Mathf.Sin(Mathf.Clamp01((flash-now)/35f) * Mathf.PI);
            return size;
        }
        internal void Build(int now)
        {
            if (mesh == null) mesh = new Mesh();
            if (built == int.MinValue || now < built || now-built >= 3)
            {
                built = now; vertices.Clear(); colors.Clear(); triangles.Clear();
                float phase = now * .065f;
                const int segments = 96;
                // Filled dark centre, with a shaded purple annulus rather than a luminous disc.
                for (int ring = 0; ring < 9; ring++) for (int i = 0; i < segments; i++)
                {
                    float inner = ring * .045f, outer = (ring+1) * .045f;
                    float a = i*Mathf.PI*2f/segments, b = (i+1)*Mathf.PI*2f/segments;
                    float light = Mathf.Sin((ring/8f)*Mathf.PI);
                    Color color = new Color(.025f+.045f*light,.014f+.012f*light,.045f+.10f*light,.98f);
                    Quad(Point(inner,a,0),Point(outer,a,0),Point(outer,b,0),Point(inner,b,0),color);
                }
                // Curving purple currents sink towards the central void.
                for (int arm = 0; arm < 6; arm++) for (int i = 0; i < 64; i++)
                {
                    float r = .035f+i*.0058f, next = r+.007f;
                    float a = arm*Mathf.PI/3f+(1f-r/Radius)*6.5f;
                    float b = arm*Mathf.PI/3f+(1f-next/Radius)*6.5f;
                    float width = .018f+.075f*(r/Radius);
                    Quad(Point(r,a-width,phase),Point(r,a+width,phase),
                        Point(next,b+width,phase),Point(next,b-width,phase),
                        new Color(.17f,.045f,.28f,.22f+.23f*r/Radius));
                }
                // A black, broken rim and fine rotating tangential streaks stay inside the same tile.
                for (int arm = 0; arm < 18; arm++) for (int i = 0; i < 28; i++)
                {
                    float t = i/28f, next = (i+1)/28f;
                    float r = .36f+.125f*t, nr = .36f+.125f*next;
                    float a = arm*Mathf.PI/9f+.95f*t;
                    float b = arm*Mathf.PI/9f+.95f*next;
                    float width = .006f+.025f*(1f-t);
                    Quad(Point(r,a-width,phase),Point(r,a+width,phase),
                        Point(nr,b+width,phase),Point(nr,b-width,phase),
                        new Color(.006f,.005f,.01f,.85f*(1f-.7f*t)));
                }
                mesh.Clear(); mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles,0); mesh.RecalculateBounds();
            }
        }
        internal void Draw(Vector3 position, int now, int born, int flash)
        {
            Build(now);
            if (material == null) material = MaterialPool.MatFrom(BaseContent.WhiteTex, ShaderDatabase.Transparent, Color.white);
            float size = Size(now,born,flash);
            position.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            Graphics.DrawMesh(mesh, Matrix4x4.TRS(position,Quaternion.identity,new Vector3(size,1f,size)),material,0);
        }
        internal void Clear() { if (mesh != null) { mesh.Clear(); UnityEngine.Object.Destroy(mesh); } mesh = null; built = int.MinValue; vertices.Clear(); colors.Clear(); triangles.Clear(); }
    }
}
