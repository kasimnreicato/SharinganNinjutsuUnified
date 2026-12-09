using System;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class BeastHostProfile
    {
        public readonly int Tails, Capacity;
        public readonly float Recovery, Move, Melee, SharpArmor, BluntArmor, BombDamage, BombRadius, BombCost;
        public int Volley => Tails >= 8 ? 3 : 1;
        public int ChargeTicks => Tails==9 ? 720 : Tails==8 ? 600 : 480;
        public float BombDiameter => Tails==9 ? 6.2f : Tails==8 ? 5.2f : 3.8f;
        public BeastHostProfile(int tails,int capacity,float recovery,float move,float melee,float sharp,float blunt,
            float bombDamage,float bombRadius,float bombCost)
        { Tails=tails;Capacity=capacity;Recovery=recovery;Move=move;Melee=melee;SharpArmor=sharp;BluntArmor=blunt;
          BombDamage=bombDamage*BeastBombTuning.DamageMultiplier;BombRadius=bombRadius;BombCost=bombCost; }
    }
    public static class BeastHostProfiles
    {
        private static readonly BeastHostProfile[] profiles =
        {
            null,
            new BeastHostProfile(1,600,2f,1f,1.15f,.45f,.35f,1000,10.8f,90),
            new BeastHostProfile(2,500,6f,1.3f,1.2f,.15f,.1f,880,9.9f,80),
            new BeastHostProfile(3,400,.8f,.8f,1.05f,.85f,.7f,600,8.1f,70),
            new BeastHostProfile(4,700,3.5f,1.1f,1.7f,.2f,.2f,680,9,85),
            new BeastHostProfile(5,650,3f,1.15f,1.3f,.2f,.2f,960,10.8f,90),
            new BeastHostProfile(6,450,1.8f,1f,1.1f,.2f,.15f,720,9,75),
            new BeastHostProfile(7,350,2.5f,1.2f,1.1f,.1f,.1f,760,9.9f,65),
            new BeastHostProfile(8,1800,10f,1.15f,1.5f,.3f,.3f,3600,18,180),
            new BeastHostProfile(9,5000,25f,1.25f,1.65f,.35f,.35f,10000,28.8f,500)
        };
        public static float CapacityBonus(int tails)=>tails==9?2000f:tails>=1&&tails<=8?1500f:0;
        public static BeastHostProfile Get(int tails) => tails >= 1 && tails <= 9 ? profiles[tails] : null;
    }

    // Stored on the unique beast's registry record, never on a copied pawn or
    // trained chakra capacity. Unsealing/resealing cannot refill the reservoir.
    public sealed class TailedBeastReservoir : IExposable
    {
        public BeastBondState bond=new BeastBondState();
        public float Capacity(int tails)=>bond.Capacity(tails);
        public float RecoveryPerSecond(int tails)=>borrowing||bond.mode!=BeastChakraMode.Off||bond.Transitioning?0:((bond.Stage==1||bond.earlyCycle)?
            (bond.recharging?Capacity(tails)*60/BeastBondState.Day:0):BeastHostProfiles.Get(tails).Recovery*(bond.Stage>=2?3:1))*(bond.recoveryFatigue230?.5f:1);
        public bool RageEnabled => bond==null||bond.CloakStage<2;
        public void ClearBondedRampage()
        {
            if(RageEnabled||rampageTails>0)return;
            if(rampaging)CancelAttack();
            rampaging=false;rampageStart=-1;
        }
        private int capacityRevision=1;
        public bool initialized, borrowing, rampaging;
        public float energy, rage;
        public int lastDrawTick=-1, rampageStart=-1, nextBombTick, chargeUntil=-1, queuedBombs;
        private int lastRagePressureTick=-1, lowMoodTicks, calmUntil;
        public int RampageTails => rampaging ? rampageTails : 0;
        private int rampageTails;
        public int chargeStart=-1,chargeTotal;
        public bool bombVolley;
        public IntVec3 bombCell=IntVec3.Invalid;
        public Map bombMap;
        public Thing bombTarget;
        public int nextSpecialTick, tailCharges=8, nextTailTick, meleeBurstTick;
        public int nextCloakSignatureTick, nextBeastSignatureTick;
        public Thing rushTarget;
        public int rushUntil;
        public void Initialize(int tails)
        {
            BeastHostProfile p=BeastHostProfiles.Get(tails);
            if (p==null) return;
            bond??=new BeastBondState();
            if (!initialized) { initialized=true;energy=Capacity(tails);rage=0;capacityRevision=1; }
            else if(capacityRevision<1){energy+=BeastHostProfiles.CapacityBonus(tails);capacityRevision=1;}
            energy=Mathf.Clamp(energy,0,Capacity(tails));rage=Mathf.Clamp(rage,0,100);ClearBondedRampage();
            // Old saves did not store a visible stage. Resume a still-active rampage.
            if (rampaging && rampageTails == 0)
            {
                rampageTails = JinchurikiRampage.TailsForRage(rage, tails);
                rage = Mathf.Max(rage, JinchurikiRampage.StartThreshold);
            }
            if ((borrowing || bond.mode != BeastChakraMode.Off || bond.Transitioning) && bond.CloakStage < 1)
            {
                borrowing = false;
                bond.Stop();
            }
        }
        public float PairedAvailable
        {
            get
            {
                bool shared = JinchurikiChakraPool.UsesSharedPool(this, out var pawn);
                return Paired(shared, pawn);
            }
        }

        private float Paired(bool shared, Pawn pawn)
        {
            if ((shared ? bond.CloakStage : bond.Stage) < 1) return 0f;
            float total = shared ? JinchurikiChakraPool.Spendable(pawn) : bond.recharging ? 0f : energy;
            return Mathf.Min(total, Mathf.Max(0f, ChakraUtility.Comp(pawn)?.chakra ?? 0f));
        }

        public float Draw(int tails,float amount,int tick,bool reckless=false)
        {
            Initialize(tails);
            if (float.IsNaN(amount) || float.IsInfinity(amount) || amount <= 0f) return 0f;
            bool shared = JinchurikiChakraPool.UsesSharedPool(this, out var pawn);
            float available = reckless
                ? shared ? JinchurikiChakraPool.Spendable(pawn) : bond.recharging ? 0f : energy
                : Paired(shared, pawn);
            float used = Mathf.Min(available, amount);
            if (used <= 0f) return 0f;
            used = shared ? JinchurikiChakraPool.Withdraw(pawn, this, tails, used, tick, reckless)
                : Withdraw(tails, used, tick, reckless);
            if (!reckless && used > 0f) ChakraUtility.Comp(pawn).Spend(used);
            return used;
        }

        // The ordinary casting path pays its entire personal share after borrowing.
        internal float DrawForCast(int tails, float totalCost, int tick)
        {
            bool shared = JinchurikiChakraPool.UsesSharedPool(this, out var pawn);
            float used = Mathf.Min(Paired(shared, pawn), totalCost * .5f);
            if (!(used > 0f) || float.IsInfinity(used)) return 0f;
            return shared ? JinchurikiChakraPool.Withdraw(pawn, this, tails, used, tick, false)
                : Withdraw(tails, used, tick, false);
        }

        internal float Withdraw(int tails, float used, int tick, bool reckless, bool pooled = false)
        {
            if (!(used > 0f)) return 0f;
            energy-=used;
            if (used>0)
            {
                bond.recoveryFatigue230=true;
                lastDrawTick=tick;
                if (!pooled && !reckless && !rampaging)
                    AddChakraRage(used/Capacity(tails)*80f+used*.01f, tick);
            }
            if (energy <= .0001f)
            {
                energy = 0f;
                if (pooled)
                {
                    if (bond.Stage == 1 || bond.earlyCycle) bond.recharging = true;
                }
                else
                {
                    bond.Exhaust();
                    borrowing = false;
                }
            }
            return used;
        }
        public void Advance(int tails,int ticks,int now)
            => Advance(tails,ticks,now,true);

        internal void AdvanceResting(int tails,int ticks,int now,bool allowRecovery)
            => Advance(tails,ticks,now,allowRecovery);

        private void Advance(int tails,int ticks,int now,bool allowRecovery)
        {
            Initialize(tails);
            bool usingBeast=borrowing||bond.mode!=BeastChakraMode.Off||bond.Transitioning;
            if(usingBeast)
            {
                float upkeep = Mathf.Max(2f, bond.DrainPerSecond) * ticks / 60f;
                if (Draw(tails, upkeep, now) < upkeep)
                {
                    bond.Stop();
                    borrowing = false;
                }
            }
            else if(allowRecovery){energy=bond.Recover(tails,energy,ticks);if(energy>=Capacity(tails)-.0001f)bond.recoveryFatigue230=false;}
            if(bond.mode!=BeastChakraMode.Off)borrowing=true;
            if (!rampaging && now - Math.Max(lastDrawTick,lastRagePressureTick) >= 300)
                rage=Mathf.Max(0,rage-.5f*ticks/60f);
            if (tails==8 && tailCharges<8 && now>=nextTailTick)
            { tailCharges++;nextTailTick=now+1200; }
        }
        public bool StartRampage(int now)
        {
            ClearBondedRampage();
            if(!RageEnabled||rampaging||now<calmUntil||rage<JinchurikiRampage.StartThreshold) return false;
            rampaging=true;rampageTails=1;borrowing=false;bond.Stop();rampageStart=now;
            CancelAttack();nextBombTick=now+60;
            return true;
        }
        internal void AddRage(float amount,int now)
        {
            if(AddChakraRage(amount,now))lastRagePressureTick=now;
        }

        internal bool AddChakraRage(float amount,int now)
        {
            if(now<calmUntil||!(amount>0f)||float.IsInfinity(amount))return false;
            rage=Mathf.Min(100f,rage+amount);
            return true;
        }

        internal bool AdvanceRampage(int tails,bool lowMood,int now)
        {
            lowMoodTicks = lowMood && now >= calmUntil && (RageEnabled || rampaging)
                ? Math.Min(JinchurikiRampage.LowMoodDelay,lowMoodTicks+60) : 0;
            if (lowMoodTicks >= JinchurikiRampage.LowMoodDelay) AddRage(2f,now);
            if (!rampaging || now-rampageStart < 60) return false;
            AddRage(1.5f,now);
            if (rampageTails >= JinchurikiRampage.TailsForRage(rage,tails)) return false;
            rampageTails++;
            return true;
        }

        internal void EndRampage(int now)
        {
            rampaging=false;rampageTails=0;rampageStart=-1;borrowing=false;rage=0;
            lowMoodTicks=0;lastRagePressureTick=-1;calmUntil=now+JinchurikiRampage.CalmTicks;
            CancelAttack();
        }

        internal void InheritRagePressure(TailedBeastReservoir previous)
        {
            rage=previous.rage;
            lastDrawTick=previous.lastDrawTick;
            lowMoodTicks=previous.lowMoodTicks;
            calmUntil=previous.calmUntil;
            lastRagePressureTick=previous.lastRagePressureTick;
            previous.rage=0;
            previous.lowMoodTicks=0;
            previous.lastRagePressureTick=-1;
        }
        public void CancelAttack()
        { queuedBombs=0;bombVolley=false;chargeUntil=-1;chargeStart=-1;chargeTotal=0;bombTarget=null;bombMap=null;bombCell=IntVec3.Invalid;rushTarget=null;rushUntil=0; }
        public void ExposeData()
        {
            Scribe_Deep.Look(ref bond,"bond");bond??=new BeastBondState();
            Scribe_Values.Look(ref capacityRevision,"capacityRevision",0);
            Scribe_Values.Look(ref initialized,"initialized");Scribe_Values.Look(ref energy,"energy");
            Scribe_Values.Look(ref rage,"rage");Scribe_Values.Look(ref borrowing,"borrowing");
            Scribe_Values.Look(ref rampaging,"rampaging");Scribe_Values.Look(ref lastDrawTick,"lastDrawTick",-1);
            Scribe_Values.Look(ref rampageStart,"rampageStart",-1);Scribe_Values.Look(ref nextBombTick,"nextBombTick");
            Scribe_Values.Look(ref rampageTails,"rampageTails");Scribe_Values.Look(ref calmUntil,"rampageCalmUntil");
            Scribe_Values.Look(ref lowMoodTicks,"rampageLowMoodTicks");
            Scribe_Values.Look(ref lastRagePressureTick,"lastRagePressureTick",-1);
            Scribe_Values.Look(ref chargeUntil,"chargeUntil",-1);Scribe_Values.Look(ref queuedBombs,"queuedBombs");
            Scribe_Values.Look(ref bombVolley,"bombVolley");
            if(Scribe.mode==LoadSaveMode.LoadingVars&&queuedBombs>1)bombVolley=true;
            Scribe_Values.Look(ref chargeStart,"chargeStart",-1);Scribe_Values.Look(ref chargeTotal,"chargeTotal");
            Scribe_Values.Look(ref bombCell,"bombCell",IntVec3.Invalid);Scribe_References.Look(ref bombMap,"bombMap");
            Scribe_References.Look(ref bombTarget,"bombTarget");Scribe_Values.Look(ref nextSpecialTick,"nextSpecialTick");
            Scribe_Values.Look(ref nextCloakSignatureTick,"nextCloakSignatureTick");
            Scribe_Values.Look(ref nextBeastSignatureTick,"nextBeastSignatureTick");
            Scribe_Values.Look(ref tailCharges,"tailCharges",8);Scribe_Values.Look(ref nextTailTick,"nextTailTick");
            Scribe_Values.Look(ref meleeBurstTick,"meleeBurstTick");Scribe_References.Look(ref rushTarget,"rushTarget");
            Scribe_Values.Look(ref rushUntil,"rushUntil");
        }
    }
}
