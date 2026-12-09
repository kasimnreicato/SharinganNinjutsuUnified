using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public enum ChakraNature { Fire,Water,Wind,Earth,Lightning }
    public static class NatureUtility
    {
        public static string Label(ChakraNature n)=>(int)n<0|| (int)n>4 ? NinjutsuSystem.NinjaLocalization.T("NAR_484D55613910") : new[]{NinjutsuSystem.NinjaLocalization.T("NAR_D4CFE8C82C9C"),NinjutsuSystem.NinjaLocalization.T("NAR_327B54D04F71"),NinjutsuSystem.NinjaLocalization.T("NAR_BE65BD5518AE"),NinjutsuSystem.NinjaLocalization.T("NAR_7C18DBA3144B"),NinjutsuSystem.NinjaLocalization.T("NAR_5DE1B913E76A")}[(int)n];
        private static readonly Dictionary<string,ChakraNature> Elements = new Dictionary<string,ChakraNature>
        {
            {"NS_GreatFireball",ChakraNature.Fire},{"NS_PhoenixFire",ChakraNature.Fire},{"NS_GreatFireAnnihilation",ChakraNature.Fire},
            {"NS_WaterClone",ChakraNature.Water},{"NS_WaterBullet",ChakraNature.Water},{"NS_WaterWall",ChakraNature.Water},{"NS_WaterShockwave",ChakraNature.Water},
            {"NS_EarthBullet",ChakraNature.Earth},{"NS_EarthWall",ChakraNature.Earth},{"NS_Swamp",ChakraNature.Earth},
            {"NS_WindBreakthrough",ChakraNature.Wind},{"NS_Rasenshuriken",ChakraNature.Wind},
            {"NS_Chidori",ChakraNature.Lightning},{"NS_GroundLightning",ChakraNature.Lightning},{"NS_LightningChakraMode",ChakraNature.Lightning}
        };
        public static bool TryNatureOf(string ability,out ChakraNature nature) { nature=(ChakraNature)(-1);if(ability!=null&&Elements.TryGetValue(ability,out nature))return true;FiveElementArtSpec art=FiveElementCatalog.Get(ability);if(art==null || (int)art.Nature<0 || (int)art.Nature>4)return false;nature=art.Nature;return true; }
        public static ChakraNature NatureOf(string ability)=>TryNatureOf(ability,out ChakraNature nature)?nature:(ChakraNature)(-1);
        public static float Power(Pawn pawn,ChakraNature nature)
        {
            var c=ChakraAffinityUtility.Get(pawn); if(c==null || !c.Knows(nature))return 1f;
            bool innate=c.innate.Contains((int)nature);
            return ChakraAffinityRules.Power(innate,c.acquired.IndexOf((int)nature))*(innate?1f+.2f*c.Practice(nature):1f)*ChakraTrainingRules.PowerFactor(pawn,nature);
        }
        public static float Cost(Pawn pawn,string ability,float baseCost)
        {
            var c=ChakraAffinityUtility.Get(pawn);float factor=1f;
            if(c!=null&&TryNatureOf(ability,out ChakraNature n))factor=ChakraAffinityRules.Cost(c.innate.Contains((int)n),c.acquired.IndexOf((int)n),c.Practice(n));
            return baseCost*factor*MasteryUtility.CostFactor(pawn,ability)*ChakraTrainingRules.CostFactor(pawn,ability);
        }
        public static float Cooldown(Pawn p,string ability){var c=ChakraAffinityUtility.Get(p);return c!=null&&TryNatureOf(ability,out ChakraNature n)?c.innate.Contains((int)n)?.8f:1.15f:1f;}
        public static float Charge(Pawn p,string ability){var c=ChakraAffinityUtility.Get(p);return c!=null&&TryNatureOf(ability,out ChakraNature n)&&c.innate.Contains((int)n)?.8f:1f;}
        public static float Range(Pawn p,string ability){var c=ChakraAffinityUtility.Get(p);return c!=null&&TryNatureOf(ability,out ChakraNature n)&&c.innate.Contains((int)n)?1f+.15f*c.Practice(n):1f;}
        public static float CounterMultiplier(ChakraNature attack,ChakraNature defense)
        { return ChakraAffinityRules.Counter((int)attack,(int)defense); }
    }
    public static class MasteryUtility
    {
        private static readonly Dictionary<string,float> BaseCosts=new Dictionary<string,float>{{"NS_GreatFireball",30f},{"NS_WaterBullet",20f},{"NS_BodyFlicker",15f},{"NS_MysticalPalm",25f},{"NS_WaterClone",0f},{"NS_ShadowClone",0f},{"NS_MultiShadowClone",0f},{"NS_Rasengan",35f},{"NS_OdamaRasengan",70f},{"NS_PhoenixFire",25f},{"NS_GreatFireAnnihilation",65f},{"NS_EarthWall",30f},{"NS_EarthBullet",25f},{"NS_Rasenshuriken",80f},{"NS_WaterWall",35f},{"NS_WaterShockwave",70f},{"NS_Swamp",45f},{"NS_WindBreakthrough",25f},{"NS_Chidori",50f},{"NS_GroundLightning",40f},{"NS_LightningChakraMode",10f},{"NS_SageMode",0f}};
        private static readonly Dictionary<string,int> BaseChargeTicks=new Dictionary<string,int>{{"NS_Rasengan",96},{"NS_OdamaRasengan",96},{"NS_GreatFireball",120},{"NS_WaterBullet",105},{"NS_BodyFlicker",45},{"NS_WaterClone",120},{"NS_ShadowClone",120},{"NS_MultiShadowClone",180},{"NS_WaterWall",120},{"NS_WaterShockwave",180},{"NS_Swamp",150},{"NS_WindBreakthrough",105},{"NS_Chidori",90},{"NS_GroundLightning",75},{"NS_Rasenshuriken",240}};
        public static float Value(Pawn pawn,string ability)=>NinjutsuPractice.Value(pawn,ability);
        public static float CostFactor(Pawn pawn,string ability)=>NinjutsuGrowth.Attack(ability)?1f-.2f*Value(pawn,ability):1f;
        public static float PowerFactor(Pawn pawn,string ability)=>NinjutsuGrowth.Attack(ability)?ChakraControlScaling.PowerFactor(pawn,ability)*NinjutsuGrowth.Power(pawn,ability)*ChakraTrainingRules.NeutralPowerFactor(pawn,ability)*(SageModeUtility.Active(pawn)?1.5f:1f)*BeastBondGameplay.Ninjutsu(pawn,ability):1f;
        public static float RangeFactor(Pawn pawn,string ability)=>(NinjutsuGrowth.Attack(ability)||ability=="NS_BodyFlicker")?ChakraControlScaling.RangeFactor(pawn,ability)*NinjutsuGrowth.Range(pawn,ability)*(SageModeUtility.Active(pawn)?1.25f:1f)*NatureUtility.Range(pawn,ability)*ChakraTrainingRules.RangeFactor(pawn,ability):1f;
        public static float ChargeFactor(Pawn pawn,string ability)
        {
            int baseTicks=FiveElementCatalog.Get(ability)?.ChargeTicks??(BaseChargeTicks.TryGetValue(ability,out int ticks)?ticks:0);
            if(ChakraTrainingRules.Instant(pawn,ability,baseTicks/60f))return 0f;
            return (NinjutsuGrowth.ChargeOnly(ability)?NinjutsuGrowth.Charge(pawn,ability):NinjutsuGrowth.Attack(ability)?Mathf.Max(.05f,1f-.35f*BeastNinjutsuBoost.Mastery(pawn,ability)):1f)*NatureUtility.Charge(pawn,ability)*ChakraTrainingRules.ChargeFactor(pawn,ability)*NinjaRules214.SealWarmup(pawn,ability)*(ability==BasicGenjutsu.Release?NinjaAttributes.ReleaseTimeFactor(pawn):1f);
        }
        public static float CooldownFactor(Pawn pawn,string ability)=>(NinjutsuGrowth.Attack(ability)?1f-.2f*Value(pawn,ability):1f)*NatureUtility.Cooldown(pawn,ability)*ChakraTrainingRules.CooldownFactor(pawn,ability);
        public static string Rank(float value)=>NinjutsuGrowth.Rank(value);
        public static string NextStage(float value)=>value>=1f?NinjutsuSystem.NinjaLocalization.T("NAR_48E3D3C59BD6"):NinjutsuSystem.NinjaLocalization.T("NAR_F23DAF499F68", NinjutsuGrowth.Rank((NinjutsuGrowth.Stage(value)+1)/4f), (NinjutsuGrowth.Stage(value)+1)*25);
        public static float ActualCost(Pawn pawn,string ability){if(Mokuton.Art(ability)!=null)return MokutonCosts.Quote(pawn,ability);float cost=FiveElementCatalog.Get(ability)!=null?FiveElementCatalog.BaseCost(pawn,ability):BaseCosts.TryGetValue(ability,out float old)?old:0f;return NatureUtility.Cost(pawn,ability,cost)*NinjutsuBalance.S.chakraCost;}
        public static float ActualCooldownSeconds(Pawn pawn,string ability){int ticks=NinjutsuBalance.BaseCooldown(ability);return ticks<=0?0f:ticks/Mathf.Max(.05f,NinjutsuBalance.S.cooldownSpeed)*CooldownFactor(pawn,ability)/60f;}
        public static float ActualChargeSeconds(Pawn pawn,string ability){var wood=Mokuton.Art(ability);if(wood!=null)return MokutonProgression.Warmup(pawn,wood);int ticks=FiveElementCatalog.Get(ability)?.ChargeTicks??(BaseChargeTicks.TryGetValue(ability,out int old)?old:0);return ticks*ChargeFactor(pawn,ability)/60f;}
        public static string Detail(Pawn pawn,Ability ability)
        {
            var wood=Mokuton.Art(ability.def.defName);if(wood!=null)return ability.def.LabelCap+"\n"+ability.def.description+"\n"+MokutonProgression.Detail(pawn,wood);
            if(ability.def.defName==FlyingRaijinComboRules.AbilityId)
                return ability.def.LabelCap+"\n"+ability.def.description+"\n"+ability.comps.OfType<CompAbilityEffect_FlyingRaijinCombo>().First().ExtraTooltipPart();
            string name=ability.def.defName;
            if (TaijutsuUtility.IsSkill(name))
            {
                var physical = ability.comps.OfType<CompAbilityEffect_Taijutsu>().FirstOrDefault();
                int stage = NinjutsuGrowth.Stage(Value(pawn, name));
                float damage = (physical?.Props.damage ?? 0f) * (1f + .3f * stage) * (TaijutsuUtility.Get(pawn)?.DamageFactor ?? 1f);
                return ability.def.LabelCap + "\n" + NinjaLocalization.T("NAR_BodySkillDetail", physical?.Cost ?? 0f, damage,
                    ability.verb.EffectiveRange, ActualCooldownSeconds(pawn, name), NinjutsuGrowth.Rank(Value(pawn, name)));
            }
            float m=Value(pawn,name),charge=ActualChargeSeconds(pawn,name),cost=ActualCost(pawn,name),cooldown=ActualCooldownSeconds(pawn,name);
            float totalPower=PowerFactor(pawn,name)*(NatureUtility.TryNatureOf(name,out ChakraNature nature)?NatureUtility.Power(pawn,nature):1f);
            string chargeText=charge>0f?NinjutsuSystem.NinjaLocalization.T("NAR_17C7DB1C47A0", charge):"";
            string controlText=ChakraControlScaling.Applies(pawn,name)
                ? NinjutsuSystem.NinjaLocalization.T("NAR_A2DBD5BA7AFB", NinjaAttributes.NinjutsuLevel(pawn), (ChakraControlScaling.PowerFactor(pawn,name)-1f)*100f, (ChakraControlScaling.RangeFactor(pawn,name)-1f)*100f)
                : NinjutsuSystem.NinjaLocalization.T("NAR_B1FE90565532");
            return NinjutsuSystem.NinjaLocalization.T("NAR_EE46C90256D4", ability.def.LabelCap, Rank(m), m*100f, cost, totalPower, NinjutsuRangeUtility.Current(pawn,name), chargeText, cooldown, controlText, NinjutsuGrowth.Rule(pawn,name), NextStage(m))+BeastNinjutsuBoost.Detail(pawn,name);
        }
    }

    public class CompProperties_ElementalNinjutsu:CompProperties_AbilityEffect
    { public float chakraCost;public string kind;public CompProperties_ElementalNinjutsu(){compClass=typeof(CompAbilityEffect_ElementalNinjutsu);} }
    public class CompAbilityEffect_ElementalNinjutsu:CompAbilityEffect
    {
        public new CompProperties_ElementalNinjutsu Props=>(CompProperties_ElementalNinjutsu)props;
        public override bool Valid(LocalTargetInfo target,bool throwMessages=false)
        {
            if(Props.kind=="chidori"&&!AttackTargets214.Attack(parent.def.defName)&&ResolveThing(parent.pawn,target)==null){if(throwMessages)Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_E718352DB69E"),parent.pawn,MessageTypeDefOf.RejectInput,false);return false;}
            return base.Valid(target,throwMessages);
        }
        private static Thing ResolveThing(Pawn caster,LocalTargetInfo target)
        {if(target.Thing!=null)return target.Thing;if(caster?.Map==null||!target.Cell.InBounds(caster.Map))return null;return target.Cell.GetThingList(caster.Map).Where(t=>t!=caster&&t.def.selectable).OrderByDescending(t=>t is Pawn).ThenByDescending(t=>t is Building).FirstOrDefault();}
        public override bool GizmoDisabled(out string reason){NinjutsuBalance.ConfigureCooldown(parent);float cost=NatureUtility.Cost(parent.pawn,parent.def.defName,Props.chakraCost);if(!ChakraUtility.CanPay(parent.pawn,cost)){reason=NinjutsuSystem.NinjaLocalization.T("NAR_753D6C8302B4", cost*NinjutsuBalance.S.chakraCost);return true;}reason=null;return false;}
        public override void Apply(LocalTargetInfo target,LocalTargetInfo dest)
        {
            Pawn caster=parent.pawn;float cost=NatureUtility.Cost(caster,parent.def.defName,Props.chakraCost);if(!ElementalPressure.Spend(caster,parent.def.defName,cost))return;base.Apply(target,dest);
            MapComponent_NinjutsuEffects fx=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuEffects>(caster.Map));IntVec3 cell=target.Cell;
            switch(Props.kind){case "waterWall":fx.StartDelayedCast(caster,parent.def.defName,120,()=>ElementalEffects.WaterWall(caster,cell));break;case "waterShockwave":fx.StartDelayedCast(caster,parent.def.defName,180,()=>fx.StartWaterShockwave(caster));break;case "swamp":fx.StartDelayedCast(caster,parent.def.defName,150,()=>ElementalEffects.Swamp(caster,cell));break;case "wind":fx.StartDelayedCast(caster,parent.def.defName,105,()=>ElementalEffects.WindBreakthrough(caster,cell));break;case "chidori":fx.StartElementalCharge(caster,target,"chidori",Mathf.RoundToInt(90f*MasteryUtility.ChargeFactor(caster,parent.def.defName)));break;case "groundLightning":fx.StartElementalCharge(caster,target,"groundLightning",Mathf.RoundToInt(75f*MasteryUtility.ChargeFactor(caster,parent.def.defName)));break;}
            ChakraUtility.Comp(caster)?.RecordUse(parent.def.defName);
        }
    }
    internal static class ElementalEffects
    {
        internal static void WaterWall(Pawn caster,IntVec3 center)
        {
            ThingDef def=DefDatabase<ThingDef>.GetNamedSilentFail("NS_WaterWallSegment");if(def==null)return;
            Vector3 facing=(center-caster.Position).ToVector3();
            if(facing.sqrMagnitude<.01f)facing=Vector3.forward;
            facing.Normalize();
            Vector3 side=new Vector3(facing.z,0f,-facing.x);
            int halfWidth=Mathf.Max(3,Mathf.RoundToInt(NinjutsuGrowth.EffectRadius(caster,"NS_WaterWall",3f)));
            float extent=halfWidth+.5f;
            Vector3 origin=center.ToVector3Shifted();
            float yaw=Mathf.Atan2(-side.z,side.x)*Mathf.Rad2Deg;
            var cells=new List<IntVec3>();var starts=new List<float>();
            int steps=Mathf.CeilToInt(extent*2f/.1f);
            // Rasterize collision cells along the actual line; render positions
            // remain continuous and never snap to the centers of those cells.
            for(int i=0;i<=steps;i++)
            {
                float offset=Mathf.Lerp(-extent,extent,i/(float)steps);
                IntVec3 cell=(origin+side*offset).ToIntVec3();
                if(cells.Count>0&&cells[cells.Count-1]==cell)continue;
                cells.Add(cell);starts.Add(i==0?-extent:offset-extent/steps);
            }
            for(int i=0;i<cells.Count;i++)
            {
                IntVec3 cell=cells[i];
                if(!cell.InBounds(caster.Map)||cell.GetFirstBuilding(caster.Map)!=null)continue;
                float end=i+1<cells.Count?starts[i+1]:extent;
                float width=end-starts[i];if(width<.01f)continue;
                var wall=(Building_WaterWall)ThingMaker.MakeThing(def);
                wall.SetupVisual(origin+side*((starts[i]+end)*.5f),yaw,width);
                wall.SetupElement(caster,ElementalPressure.Strength(caster,ChakraNature.Water));
                GenSpawn.Spawn(wall,cell,caster.Map,WipeMode.Vanish);
            }
        }
        internal static void Swamp(Pawn caster,IntVec3 center)
        {ThingDef d=DefDatabase<ThingDef>.GetNamedSilentFail("NS_SwampField");if(d!=null){SwampField f=(SwampField)GenSpawn.Spawn(ThingMaker.MakeThing(d),center,caster.Map);f.Setup(caster);}}
        internal static void WindBreakthrough(Pawn caster,IntVec3 target)
        {
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuEffects>(caster.Map)).StartWindWave(caster,target);
        }
        internal static void Chidori(Pawn caster,LocalTargetInfo target,bool allowWater=true)
        {
            Thing victim=target.Thing??target.Cell.GetFirstPawn(caster.Map) as Thing??target.Cell.GetFirstBuilding(caster.Map);
            IntVec3 cell=victim?.Position??target.Cell;
            if(victim==null)AttackTargets214.EmptyImpact(caster,"NS_Chidori",cell,58f,DamageDefOf.Cut);
            else
            {
                if(!LightningBatteryCharging.TryCharge(caster,"NS_Chidori",victim))
                    NatureCombat.Hit(victim,new DamageInfo(DamageDefOf.Cut,58f*NatureUtility.Power(caster,ChakraNature.Lightning)*
                        MasteryUtility.PowerFactor(caster,"NS_Chidori")*NinjutsuBalance.S.damage,22f,-1f,caster),ChakraNature.Lightning);
                FleckMaker.Static(cell,caster.Map,FleckDefOf.ExplosionFlash,1.2f);
            }
            LightningArts.ConductAtImpact(caster,"NS_Chidori",cell,victim,18f,120,LightningBatteryCharging.Volley(caster),allowWater);
        }
        internal static void GroundLightning(Pawn caster,LocalTargetInfo target)
        {
            if((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_LightningArts>(caster.Map)).TryBeginGroundContact(caster,target.Cell))return;
            HediffDef wetDef=DefDatabase<HediffDef>.GetNamedSilentFail("NS_Wet");Thing first=target.Thing??target.Cell.GetThingList(caster.Map).Where(t=>t!=caster&&t.def.useHitPoints).OrderByDescending(t=>t is Pawn).FirstOrDefault();List<Thing> chain=new List<Thing>();if(first!=null)chain.Add(first);IntVec3 searchFrom=first?.Position??target.Cell;while(chain.Count<6){bool sourceWet=chain.LastOrDefault() is Pawn sourcePawn&&wetDef!=null&&sourcePawn.health.hediffSet.HasHediff(wetDef);float radius=(sourceWet?7.5f:5f)*MasteryUtility.RangeFactor(caster,"NS_GroundLightning");Thing next=caster.Map.listerThings.AllThings.Where(t=>t.Spawned&&t!=caster&&t.def.useHitPoints&&!chain.Contains(t)&&t.Position.DistanceTo(searchFrom)<=radius).OrderByDescending(t=>t.HostileTo(caster)).ThenBy(t=>t.Position.DistanceTo(searchFrom)).FirstOrDefault();if(next==null)break;chain.Add(next);searchFrom=next.Position;}float power=NatureUtility.Power(caster,ChakraNature.Lightning)*MasteryUtility.PowerFactor(caster,"NS_GroundLightning");foreach(Thing thing in chain){if(LightningBatteryCharging.TryCharge(caster,"NS_GroundLightning",thing,LightningBatteryCharging.Volley(caster))){LightningArts.Spark(thing.DrawPos,caster.Map,1f);continue;}Pawn p=thing as Pawn;bool wet=p!=null&&wetDef!=null&&p.health.hediffSet.HasHediff(wetDef);bool connected=NatureCombat.Hit(thing,new DamageInfo(DamageDefOf.Burn,24f*power*(wet?1.5f:1f)*NinjutsuBalance.S.damage,10f,-1f,caster),ChakraNature.Lightning,LightningBatteryCharging.Volley(caster));if(connected&&(thing is Pawn||thing.def.building!=null))thing.TakeDamage(new DamageInfo(DamageDefOf.EMP,12f*power*(wet?1.5f:1f)*NinjutsuBalance.S.damage,0f,-1f,caster));FleckMaker.Static(thing.Position,caster.Map,FleckDefOf.ExplosionFlash,.9f);}
            List<IntVec3> trail=new List<IntVec3>();IntVec3 previous=caster.Position;IEnumerable<IntVec3> destinations=chain.Count>0?chain.Select(t=>t.Position):new[]{target.Cell};foreach(IntVec3 destination in destinations){int steps=Math.Max(1,Mathf.CeilToInt(previous.DistanceTo(destination)));for(int i=1;i<=steps;i++){float t=i/(float)steps;IntVec3 c=new IntVec3(Mathf.RoundToInt(Mathf.Lerp(previous.x,destination.x,t)),0,Mathf.RoundToInt(Mathf.Lerp(previous.z,destination.z,t)));if(c.InBounds(caster.Map)&&!trail.Contains(c))trail.Add(c);}previous=destination;}(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuEffects>(caster.Map)).StartLightningTrail(trail);
            var struck=new HashSet<Thing>(chain);
            foreach(IntVec3 cell in trail)if(LightningArts.TryWaterContact(caster,"NS_GroundLightning",cell,struck,18f,120,
                LightningBatteryCharging.Volley(caster)))break;
            LightningArts.Conduct(caster,"NS_GroundLightning",trail.Where(c=>FiveElementUtility.IsMetal(c,caster.Map)&&
                !FiveElementUtility.IsConductiveWater(c,caster.Map)),struck,18f,120,LightningBatteryCharging.Volley(caster),180,false);
        }
    }
    public class Building_WaterWall:Building
    {
        private int age;
        private int lifetime=900;
        private Vector3 visualOrigin;
        private float visualYaw;
        private float visualWidth=1f;
        private bool oriented;
        private Pawn caster;
        private float pressure=1f;
        public float Pressure=>pressure;
        public void SetupElement(Pawn owner,float strength){caster=owner;pressure=Mathf.Max(1f,strength);lifetime=Mathf.RoundToInt(900f*ChakraTrainingRules.DurationFactor(owner,ChakraNature.Water));}
        public override void SpawnSetup(Map map,bool respawningAfterLoad)
        {
            base.SpawnSetup(map,respawningAfterLoad);
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_SharedWaterVisuals>(map)).Register(this);
            RefreshWater();
        }
        private void RefreshWater()
        {
            if(!Spawned)return;
            if(!(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(Map)).Touch(caster,ChakraNature.Water,Position,30,pressure))
            {FleckMaker.ThrowSmoke(visualOrigin,Map,1.5f);Destroy(DestroyMode.Vanish);return;}
            FiveElementUtility.Extinguish(Position,Map,caster,pressure);
        }
        public override void DeSpawn(DestroyMode mode=DestroyMode.Vanish)
        {
            if(Spawned)
            {
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_SharedWaterVisuals>(Map)).Unregister(this);
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(Map)).ReleaseWaterWall(Position,caster,pressure);
            }
            base.DeSpawn(mode);
        }
        public void SetupVisual(Vector3 origin,float yaw,float width)
        {visualOrigin=origin;visualYaw=yaw;visualWidth=width;oriented=true;}
        protected override void Tick()
        {
            base.Tick();
            if (++age >= lifetime) { Destroy(DestroyMode.Vanish); return; }
            if(age%15==0){RefreshWater();if(!Spawned)return;}
            if (age < 45 && (age + thingIDNumber) % 12 == 0)
                SharedWaterVisuals.Ripple(oriented?visualOrigin:Position.ToVector3Shifted(), Map, .9f, 1f);
        }
        protected override void DrawAt(Vector3 drawLoc, bool flip = false) { }
        internal void QueueVisual(WaterMeshBatch batch)
        {
            // Overlapping native water textures connect adjacent barrier cells.
            // Rise and retreat use the saved lifetime rather than new particles.
            float envelope = Mathf.Min(Mathf.Clamp01(age / 35f), Mathf.Clamp01((lifetime - age) / 45f));
            if (envelope <= .01f) return;
            float phase = age * .085f + Position.x * .8f + Position.z * .8f;
            WaterWallVisual.Draw(batch, Map, oriented?visualOrigin:DrawPos, envelope, phase, visualYaw, visualWidth);
        }
        internal void QueueVisual(WaterArtMeshDrawer drawer)
        {
            float envelope = Mathf.Min(Mathf.Clamp01(age / 28f), Mathf.Clamp01((lifetime - age) / 40f));
            if (envelope <= .01f) return;
            float phase = age * .095f + Position.x * .85f + Position.z * .85f;
            WaterArtVisuals.DrawWaterWallSegment(drawer, oriented ? visualOrigin : DrawPos, envelope, phase, visualYaw, visualWidth);
        }
        public override void ExposeData()
        {
            base.ExposeData(); Scribe_Values.Look(ref age,"age");Scribe_Values.Look(ref lifetime,"waterWallLifetime",900);
            Scribe_Values.Look(ref visualOrigin,"waterWallVisualOrigin");
            Scribe_Values.Look(ref visualYaw,"waterWallVisualYaw");
            Scribe_Values.Look(ref visualWidth,"waterWallVisualWidth",1f);
            Scribe_Values.Look(ref oriented,"waterWallOriented");
            Scribe_References.Look(ref caster,"waterWallCaster");
            Scribe_Values.Look(ref pressure,"waterWallPressure",1f);
        }
    }

    public class TimedElementalEffect:Thing
    {private int age;protected override void Tick(){base.Tick();if(++age>=35)Destroy(DestroyMode.Vanish);}public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref age,"age");}}
    public class ElementalChargeVisual:Thing
    {private Pawn caster;public void Setup(Pawn pawn){caster=pawn;}public override Vector3 DrawPos=>caster?.Spawned==true?caster.DrawPos+new Vector3(.45f,.2f,.15f):base.DrawPos;protected override void Tick(){base.Tick();if(caster?.Spawned!=true)Destroy(DestroyMode.Vanish);}protected override void DrawAt(Vector3 drawLoc,bool flip=false){float pulse=1f+.08f*Mathf.Sin(Find.TickManager.TicksGame*.25f);Graphics.DrawMesh(MeshPool.GridPlane(def.graphicData.drawSize*pulse),DrawPos,Quaternion.identity,Graphic.MatSingle,0);}public override void ExposeData(){base.ExposeData();Scribe_References.Look(ref caster,"caster");}}

    public partial class MapComponent_NinjutsuEffects
    {
        private readonly List<ElementalCharge> elementalCharges=new List<ElementalCharge>();
        private readonly List<WindWave> windWaves=new List<WindWave>();
        private readonly List<LightningNode> lightningNodes=new List<LightningNode>();
        private readonly List<WaterShockwave> waterShockwaves=new List<WaterShockwave>();
        private List<FloodedCell> floodedCells=new List<FloodedCell>();
        public override void ExposeData()
        {
            base.ExposeData();Scribe_Collections.Look(ref floodedCells,"waterShockwaveFloodedCells",LookMode.Deep);if(Scribe.mode==LoadSaveMode.PostLoadInit&&floodedCells==null)floodedCells=new List<FloodedCell>();
        }
        public void StartWindWave(Pawn caster,IntVec3 target)
        {
            Vector3 dir=(target-caster.Position).ToVector3();dir.y=0;if(dir.sqrMagnitude<.01f)return;dir.Normalize();
            const string ability="NS_WindBreakthrough";
            float factor=MasteryUtility.RangeFactor(caster,ability);
            AbilityDef def=DefDatabase<AbilityDef>.GetNamedSilentFail(ability);
            float range=NinjutsuRangeUtility.Current(caster,ability);
            windWaves.Add(new WindWave{caster=caster,origin=caster.Position,dir=dir,distance=0,tick=0,
                volley=LightningBatteryCharging.Volley(caster),maxDistance=range,rangeFactor=factor,
                power=NatureUtility.Power(caster,ChakraNature.Wind)*MasteryUtility.PowerFactor(caster,ability)});
        }
        public void StartLightningTrail(List<IntVec3> cells){for(int i=0;i<cells.Count;i++)lightningNodes.Add(new LightningNode{cell=cells[i],ticks=i*2});}
        public void StartWaterShockwave(Pawn caster)
        {
            if(caster?.Spawned!=true||caster.Map!=map)return;
            float radius=NinjutsuGrowth.EffectRadius(caster,"NS_WaterShockwave",14f);
            bool fluid=Visuals215.WaterBridge.Enabled&&(NinjaMapComponents225.Get<Visuals215.WaterFlowMap>(map)?.Shockwave(caster,radius)??false);
            waterShockwaves.Add(new WaterShockwave{caster=caster,origin=caster.Position,radius=0,maxRadius=radius,fluidVisual=fluid,power=NatureUtility.Power(caster,ChakraNature.Water)*MasteryUtility.PowerFactor(caster,"NS_WaterShockwave"),nextTick=Find.TickManager.TicksGame,volley=LightningBatteryCharging.Volley(caster)});
        }
        public void StartElementalCharge(Pawn caster,LocalTargetInfo target,string kind,int ticks)
        {if(caster?.Spawned!=true)return;caster.pather.StopDead();Thing resolved=target.Thing??target.Cell.GetThingList(caster.Map).Where(t=>t!=caster&&t.def.selectable).OrderByDescending(t=>t is Pawn).ThenByDescending(t=>t is Building).FirstOrDefault();ElementalChargeVisual visual=null;if(kind=="chidori"){if(!NinjutsuStageAudio.Handles("NS_Chidori","charge"))NinjutsuAbilitySound.PlayAtCaster(caster,"NS_ChidoriSound");ThingDef d=DefDatabase<ThingDef>.GetNamedSilentFail("NS_ChidoriChargeEffect");if(d!=null){visual=(ElementalChargeVisual)GenSpawn.Spawn(ThingMaker.MakeThing(d),caster.Position,caster.Map);visual.Setup(caster);}}NinjutsuCastFeedback.BeginCustom(caster,kind=="chidori"?"NS_Chidori":"NS_GroundLightning");elementalCharges.Add(new ElementalCharge{caster=caster,target=resolved?.Position??target.Cell,targetThing=resolved,kind=kind,ticks=ticks,totalTicks=ticks,visual=visual,snapshot=BeastNinjutsuBoost.Capture(caster,kind=="chidori"?"NS_Chidori":"NS_GroundLightning")});}
        private void TickElementalCharges()
        {
            for(int i=elementalCharges.Count-1;i>=0;i--){ElementalCharge a=elementalCharges[i];using var boostScope=BeastNinjutsuBoost.Enter(a.caster,a.kind=="chidori"?"NS_Chidori":"NS_GroundLightning",a.snapshot);if(a.caster?.Spawned!=true||NinjutsuCastState.Interrupted(a.caster)){if(a.visual?.Destroyed==false)a.visual.Destroy();NinjutsuCastFeedback.EndCustom(a.caster,true);elementalCharges.RemoveAt(i);continue;}a.caster.pather.StopDead();NinjutsuCastFeedback.UpdateCustom(a.caster,1f-a.ticks/(float)Mathf.Max(1,a.totalTicks));if(a.targetThing?.Spawned==true&&a.targetThing.Map==map)a.target=a.targetThing.Position;if(a.kind=="groundLightning"&&a.ticks%5==0){EmitLightning(a.caster.Position,2.1f,true);foreach(IntVec3 c in GenAdj.CellsAdjacent8Way(a.caster).InRandomOrder().Take(2))EmitLightning(c,.8f,false);}if(--a.ticks>0)continue;if(a.visual?.Destroyed==false)a.visual.Destroy();NinjutsuCastFeedback.EndCustom(a.caster,false);NinjutsuStageAudio.Release(a.caster,a.kind=="chidori"?"NS_Chidori":"NS_GroundLightning");if(a.kind=="chidori")StartFastDash(a.caster,a.target,"chidori",a.targetThing);else ElementalEffects.GroundLightning(a.caster,a.targetThing!=null&&!a.targetThing.Destroyed?new LocalTargetInfo(a.targetThing):new LocalTargetInfo(a.target));elementalCharges.RemoveAt(i);}
            for(int i=lightningNodes.Count-1;i>=0;i--){LightningNode n=lightningNodes[i];if(--n.ticks>0)continue;EmitLightning(n.cell,2.15f,i%3==0);foreach(IntVec3 c in GenAdj.CellsAdjacent8Way(new TargetInfo(n.cell,map)).InRandomOrder().Take(2))EmitLightning(c,.7f,false);lightningNodes.RemoveAt(i);}
            TickWaterShockwaves();
            TickFloodRestoration();
            FleckDef airPuff=DefDatabase<FleckDef>.GetNamedSilentFail("AirPuff"),dustLong=DefDatabase<FleckDef>.GetNamedSilentFail("DustPuffLong"),smoke=DefDatabase<FleckDef>.GetNamedSilentFail("Smoke");for(int i=windWaves.Count-1;i>=0;i--){WindWave w=windWaves[i];if(w.caster?.Spawned!=true){windWaves.RemoveAt(i);continue;}if(++w.tick%3!=0)continue;if(w.distance>=w.maxDistance+12f){windWaves.RemoveAt(i);continue;}w.distance+=1f;Vector3 perp=new Vector3(-w.dir.z,0,w.dir.x);float range=Mathf.Max(1f,w.rangeFactor);int baseHalf=Mathf.Clamp(1+Mathf.FloorToInt(w.distance/range/3f),1,12);int half=Mathf.Max(1,Mathf.RoundToInt(baseHalf*range));HashSet<IntVec3> row=new HashSet<IntVec3>();for(int s=-half;s<=half;s++){Vector3 pos=w.origin.ToVector3()+w.dir*w.distance+perp*s;IntVec3 c=new IntVec3(Mathf.RoundToInt(pos.x),0,Mathf.RoundToInt(pos.z));if(c.InBounds(map))row.Add(c);}foreach(IntVec3 c in row){Vector3 pos=c.ToVector3Shifted();float opacity=w.distance<=w.maxDistance?1f:Mathf.Clamp01((w.maxDistance+12f-w.distance)/12f);WindFlowVisual.BreakthroughRow(pos,map,Mathf.Min(3.2f,1.1f+.08f*Mathf.Min(w.distance,w.maxDistance*.5f)),opacity);if(w.distance>w.maxDistance)continue;if(!ElementalPressure.Wind(w.caster,c,map))continue;Pawn p=c.GetFirstPawn(map);if(p!=null&&p!=w.caster&&!ShadowCloneNinjutsuSafety.Protects(w.caster,p)){IntVec3 push=p.Position+new IntVec3(Math.Sign(w.dir.x),0,Math.Sign(w.dir.z));if(push.InBounds(map)&&push.Walkable(map)&&push.GetFirstPawn(map)==null)NinjaKnockbackMovement.Move(p,push);NatureCombat.Hit(p,new DamageInfo(DamageDefOf.Blunt,4f*w.power,1f,-1f,w.caster),ChakraNature.Wind,w.volley);}}}
        }
        private class ElementalCharge{public Pawn caster;public IntVec3 target;public Thing targetThing;public string kind;public int ticks;public int totalTicks;public ElementalChargeVisual visual;public NinjutsuCastSnapshot snapshot;}
        private void EmitLightning(IntVec3 cell,float scale,bool flash)
        {if(!cell.InBounds(map))return;Vector3 pos=cell.ToVector3Shifted();FleckDef glow=DefDatabase<FleckDef>.GetNamedSilentFail("LightningGlow"),spark=DefDatabase<FleckDef>.GetNamedSilentFail("ElectricalSpark"),sparkFlash=DefDatabase<FleckDef>.GetNamedSilentFail("SparkFlash"),explosion=DefDatabase<FleckDef>.GetNamedSilentFail("ExplosionFlash");if(glow!=null)FleckMaker.Static(pos,map,glow,scale);if(spark!=null)FleckMaker.Static(pos,map,spark,scale*.8f);if(flash&&sparkFlash!=null)FleckMaker.Static(pos,map,sparkFlash,scale*.7f);if(flash&&explosion!=null)FleckMaker.Static(pos,map,explosion,scale*.35f);FleckMaker.ThrowMicroSparks(pos,map);}
        private class WindWave{public Pawn caster;public IntVec3 origin;public Vector3 dir;public float distance;public int tick;public float maxDistance;public int volley;public float power;public float rangeFactor;public object repelledBy;}
        private class LightningNode{public IntVec3 cell;public int ticks;}
        private void TickWaterShockwaves()
        {
            int now=Find.TickManager.TicksGame;TerrainDef shallow=TerrainDefOf.WaterShallow;HediffDef wetDef=DefDatabase<HediffDef>.GetNamedSilentFail("NS_Wet");
            for(int i=waterShockwaves.Count-1;i>=0;i--){WaterShockwave wave=waterShockwaves[i];if(wave.caster?.Spawned!=true||wave.caster.Map!=map){waterShockwaves.RemoveAt(i);continue;}if(now<wave.nextTick)continue;wave.nextTick=now+4;float previous=wave.radius;wave.radius=Mathf.Min(wave.maxRadius,wave.radius+1f);foreach(IntVec3 cell in GenRadial.RadialCellsAround(wave.origin,wave.radius,true)){float distance=cell.DistanceTo(wave.origin);if(distance<=previous||distance>wave.radius||!cell.InBounds(map))continue;Vector3 pos=cell.ToVector3Shifted();if(!wave.fluidVisual){SharedWaterVisuals.Static("WaterSplash",pos,map,1.1f);SharedWaterVisuals.Static("GroundWaterSplash",pos,map,.8f);}if(!FiveElementUtility.Extinguish(cell,map,wave.caster))continue;Pawn victim=cell.GetFirstPawn(map);if(victim!=null&&victim!=wave.caster&&victim.HostileTo(wave.caster)){bool connected=NatureCombat.Hit(victim,new DamageInfo(DamageDefOf.Blunt,14f*wave.power,2f,-1f,wave.caster),ChakraNature.Water,wave.volley);if(connected&&wetDef!=null&&!victim.Dead){Hediff old=victim.health.hediffSet.GetFirstHediffOfDef(wetDef);if(old!=null)victim.health.RemoveHediff(old);victim.health.AddHediff(wetDef);}if(connected&&!victim.Dead&&victim.Spawned&&victim.Map==map){IntVec3 delta=victim.Position-wave.origin;IntVec3 push=victim.Position+new IntVec3(Math.Sign(delta.x),0,Math.Sign(delta.z))*2;if(push.InBounds(map)&&push.Walkable(map)&&push.GetFirstPawn(map)==null){NinjaKnockbackMovement.Move(victim,push);}}}TerrainDef original=map.terrainGrid.TerrainAt(cell);if(original!=null&&!original.IsWater&&cell.GetEdifice(map)==null){FloodedCell existing=floodedCells.FirstOrDefault(f=>f.cell==cell);int restore=now+15000+Mathf.RoundToInt(distance*24f);if(existing==null){floodedCells.Add(new FloodedCell{cell=cell,original=original,restoreTick=restore});map.terrainGrid.SetTerrain(cell,shallow);}else existing.restoreTick=Mathf.Max(existing.restoreTick,restore);}}
                if(wave.radius>=wave.maxRadius)waterShockwaves.RemoveAt(i);
            }
        }
        public void EvaporateFlood(IntVec3 cell)
        {
            FloodedCell flood = floodedCells.FirstOrDefault(f => f.cell == cell);
            if (flood == null) return;
            if (cell.InBounds(map) && map.terrainGrid.TerrainAt(cell) == TerrainDefOf.WaterShallow)
                map.terrainGrid.SetTerrain(cell, flood.original);
            floodedCells.Remove(flood);
        }
        private void TickFloodRestoration()
        {
            if(Find.TickManager.TicksGame%15!=0)return;int now=Find.TickManager.TicksGame;for(int i=floodedCells.Count-1;i>=0;i--){FloodedCell flood=floodedCells[i];if(now<flood.restoreTick)continue;if(flood.cell.InBounds(map)&&map.terrainGrid.TerrainAt(flood.cell)==TerrainDefOf.WaterShallow)map.terrainGrid.SetTerrain(flood.cell,flood.original);floodedCells.RemoveAt(i);}
        }
        private class WaterShockwave{public bool fluidVisual;public Pawn caster;public IntVec3 origin;public float radius;public float maxRadius;public float power;public int nextTick;public int volley;}
        private class FloodedCell:IExposable
        {
            public IntVec3 cell;public TerrainDef original;public int restoreTick;
            public void ExposeData(){Scribe_Values.Look(ref cell,"cell");Scribe_Defs.Look(ref original,"originalTerrain");Scribe_Values.Look(ref restoreTick,"restoreTick");}
        }
    }
    public class SwampField:Thing
    {
        private int age;private Pawn caster;private float radius=5f;
        private readonly Dictionary<int,IntVec3> footprints=new Dictionary<int,IntVec3>();
        private static HediffDef slow;
        public float EffectRadius=>radius;
        internal float VisibleRadius=>radius*EarthPresentation.Ease((age-7)/37f);
        public void Setup(Pawn p){caster=p;radius=NinjutsuGrowth.EffectRadius(p,"NS_Swamp",5f);}
        protected override void Tick()
        {
            base.Tick();
            if(++age>=1800){Destroy(DestroyMode.Vanish);return;}
            bool visual=EarthPresentation.Enabled;
            if(age%(visual?12:60)!=0)return;
            slow??=DefDatabase<HediffDef>.GetNamedSilentFail("NS_SwampSlow");
            if(slow==null)return;
            float extent=visual?VisibleRadius:radius;
            if(extent<=.01f)return;
            foreach(Pawn pawn in Map.mapPawns.AllPawnsSpawned)
            {
                if(pawn==caster)continue;
                IntVec3 offset=pawn.Position-Position;
                bool inside=visual?EarthPresentation.MudContains(offset.ToVector3(),extent):offset.LengthHorizontalSquared<=extent*extent;
                if(!inside){if(visual)footprints.Remove(pawn.thingIDNumber);continue;}
                Hediff status=pawn.health.hediffSet.GetFirstHediffOfDef(slow)??pawn.health.AddHediff(slow);
                status.Severity=1f;
                if(!visual)continue;
                var duration=status.TryGetComp<HediffComp_Disappears>();
                if(duration!=null)duration.ticksToDisappear=180;
                if(footprints.TryGetValue(pawn.thingIDNumber,out var prior)&&prior==pawn.Position)continue;
                footprints[pawn.thingIDNumber]=pawn.Position;
                EarthPresentation.Burst(Map,pawn.DrawPos,.72f,thingIDNumber^pawn.thingIDNumber^age,Vector3.zero);
            }
        }
        protected override void DrawAt(Vector3 drawLoc,bool flip=false)
        {
            if(!EarthPresentation.Enabled)
            {Graphics.DrawMesh(MeshPool.GridPlane(def.graphicData.drawSize*(radius/5f)),drawLoc,Quaternion.identity,Graphic.MatSingle,0);return;}
            float extent=VisibleRadius;
            if(age<44)EarthPresentation.Fissure(drawLoc,radius*.8f*EarthPresentation.Ease(age/17f),thingIDNumber%360);
            if(extent>.01f)EarthPresentation.Mud(drawLoc,extent,age,thingIDNumber);
        }
        public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref age,"age");Scribe_References.Look(ref caster,"caster");Scribe_Values.Look(ref radius,"effectRadius",5f);}
    }
}
