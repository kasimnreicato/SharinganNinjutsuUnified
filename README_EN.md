# Reborn in RimWorld: Rise of the Strongest Shinobi

## Wood Release bloodline (2026-11-24)

Adds 24 independent Wood Release arts and the Buddha Assault derivative. Ordinary ninjas need Water, Earth and implanted Hashirama Cells, in any order. Wood is a combined bloodline, not a sixth basic nature. Losing eligibility disables casting while retaining learned arts and mastery. Cells default to 1.7x capacity, 1.5x recovery and 3x natural wound healing, without duplicate stacking.

Each art grows independently through levels 1–5 and costs a percentage of maximum chakra, with 100/95/90/85/80 percent level multipliers. The Ninja Information Wood page lists nine branches, requirements and live costs, range, cooldown and duration. All 25 commands have separately designed transparent icons. Major constructs have dedicated world sprites.

House templates offer whole-footprint previews and rotation. Creation dynamically discovers legitimate pure-wood products from loaded definitions, with search, categories, quantity and quality previews. Puppet vessels and Chemfuel are excluded. Canceled, invalid or rolled-back creation is free; orders exceeding the 90-percent cap must be reduced. Houses, ordinary trees, bridges, walls and items persist independently of their caster.

Temporary constructs have native durability, bindings, expiration and saved state. Pollen affects everyone except its caster; mechs resist pollen but not physical roots. Kamui removal releases associated bindings. Dragons use absorbed chakra for their own maintenance. NPC tactics consider enemies, allies, beast forms, reserves and cooldowns. Wood settings and developer-only tools are included.

2.0.172: Corrected Rasenshuriken flight rotation, including afterimages, internal wind and particles.

2.0.171: Rasenshuriken uses a rotating circular wind ring and an opaque pale-blue core. Fine internal wind cuts rotate in separate layers, with flowing outer air bands, glow and particles. Combat values are unchanged.

2.0.170: Rasenshuriken now has an opaque bright white core, flickering charge, flowing wind streaks and pulsing glow. Wind discs and outer blades rotate in the corrected direction, without modulo-induced jumps. Combat values are unchanged.

2.0.169: Rasenshuriken visual update. A full circular wind disc forms above the caster, around an independently rotating blue-white core. Flight retains the disc and short afterimages; impact expands rotating outer wind blades around the central sphere, then fades. Damage, radius, lifetime and Sage Mode throwing requirements are unchanged.

# 2.0.168 Individual technique icons

105 independently designed transparent256x256 icons cover98 active abilities and7 separate jinchuriki commands: Tailed Beast Ball, volley, tail regeneration, Boil Release charge, scale wind shot, chakra support, and hostile-intent sensing. Ability identities, gameplay rules, and original assets are preserved. Both1.6 and1.7 use the same artwork.

# 2.0.167 Tooltip and ocular bar safeguards

Our tooltip regions skip null/blank text, menu signals normalize missing descriptions, and the ocular bar skips invalid component/pawn references while restoring font/alignment in finally. Vanilla and other mods tooltip handlers are not patched. A supplied ActiveTip.FinalText exception stack confirms a tooltip drawing failure. The complete original log and affected assembly version are still unavailable; an adjacent trader warning or a base-type callvirt token does not establish the tooltip source. This is defensive hardening, not a claim that the whole-UI disappearance was reproduced.

# 2.0.166 Summoning contracts and growth

Use the command deck Summons page or right-click a tamed colony animal with a ninja selected. The ninja approaches, spends 25 chakra and stores the original animal with the same clone exit smoke, dust and sound. The page shows each owner's pets, health, status, level, XP and summon cost, with summon/recall/end-contract actions. Ending a contract returns the original colony animal.

Base summon cost is ceil(clamp(20 + 10 × native body size, 20, 100) × (1 + cost-per-level × levels gained)), also respecting the global chakra cost multiplier. Summoned animals gain an additional 20% melee damage, render 25% larger on the map, assist against nearby enemies and follow their owner. Portraits and occupied cells stay native.

Level cap 20. Defaults per level: +4% damage, +4% maximum health, +0.5% move speed and +5% summon cost. Contract time gives 40 XP/day even while stored. Actual hostile damage gives 0.5 XP/point, friendly damage gives none, and combat XP is capped at 200/day. The next level costs 100 + 25 × (current level − 1) XP. Rates are adjustable in Summoning growth settings. Growth belongs to the original animal and survives ending/re-signing a contract.

Lethal damage is intercepted, the real animal retreats into storage and is stabilized, and a mandatory one-day recovery blocks summoning or early release. Owner loss releases deployed pets or safely returns stored pets after recovery; unavailable maps delay return without discarding them. Native saves retain the real pawn, cargo, training, bonds and growth.

# 2.0.165 Folder menu fix

Capture tab right-click before its button handles the event. Categories also exposes rename/delete for every custom folder. Deleting a folder preserves learned jutsu.

# 2.0.164 Command memory and native tool bursts

Smoke uses the native smoke explosion and blind smoke; flash uses the native stun explosion visuals and sound while preserving flesh-only blindness/stun. Mystical Palm walks into legal range before the native cast. Each pawn remembers whether the command panel was open; deselection hides it without forgetting. Right-click an art to set a saved cast level, left-click to target directly. Existing mastery limits still apply.

# 2.0.163 Ninja command deck

A movable, resizable per-pawn command panel with live resources, skills, controls, favorites, main-bar pins, custom folders and drag organization. Right-click the launcher to choose a selected pawn. Inventory tools retain native jobs and consumption; stored weapons can be equipped without discarding the old weapon. Animal contracts and Strength of a Hundred remain unimplemented.

# 2.0.162 Elite raids and combat AI

Elite events are normal two-person assaults with equipment and opening fourth-form Susanoo. Jutsu and weapons deal normal lethal damage. Elite binding, abduction, rescue deadlines and follow-up extraction raids are retired. Existing hunts migrate; living legacy captives return as the same pawn to an available player home, or remain safely retained until a home is available. Enemy AI settings control offensive jutsu, area jutsu, repositioning, healing and cast interval. Wealth eligibility remains >=200,000 with a colony jinchuriki, two attackers and existing event cooldowns.

# 2.0.161 · Enemy combat decisions and hunter teamwork

Enemy ocular AI now distinguishes the player-only undrafted UI restriction from actual cast eligibility; resources, cooldowns and target checks remain enforced.

Hostile ninja rank visible threats and known skills using distance, crowd size, chakra reserve and recent casts. Existing infiltration, Susanoo opening, attack pacing and friendly-fire checks remain in effect. Large area attacks prefer clusters; ranged ninja can retreat using a paid native Body Flicker or reachable walking cell, and use Mystical Palm on injuries when not under nearby pressure.

Jinchuriki hunters split capture and cover duties, take over if the carrier is incapacitated, rotate nonlethal binding and ocular stun, and escort the living captive. Fire, suffocation, bleeding, Tsukuyomi, Kamui and Kotoamatsukami are excluded from capture tactics. Manual player orders, existing hunt/rescue timers and unique beast ownership remain unchanged. AI memories and cooldowns persist across saves.

# 2.0.160 · Elite hunter deployment

Elite hunters open fourth-form Susanoo on map entry, before approaching or seeing the host. Opening is recorded only after the actual shield exists, and broken shields are not refilled by patrol ticks or reloads. New elites wear Good-quality dark clothing, armor, outerwear and headgear; cold maps use wool parkas and tuques. Existing healthy hostile elites in active operations receive a one-time outfit repair. Downed, dead or captured pawns are excluded, and stripped equipment is not repeatedly regenerated. The 200,000 minimum without an upper limit and the existing capture, rescue and unique-beast rules are preserved.

# 2.0.159 · Jinchuriki hunting wealth threshold

Hunts require home wealth of at least 200,000, with no upper limit. Existing saves preserve their scheduled checks, active hunts and 30-day cooldown instead of restarting the initial 1–3-day wait. The ten-day rescue rules are preserved.

# 2.0.158 · Susanoo movement and jinchuriki hunts

- Active Susanoo ignores incoming attack stagger and terrain step penalties. Walls, impassable cells and opening doors still apply.
- Before mutual recognition, a colony jinchuriki receives Burden of the beast: -5 mood and -15 opinion from other colonists. Both situational effects end at the existing recognition stage.
- A physically present host at a home with 200,000–400,000 wealth can attract two elite missing-nin. Initial checks start after 1–3 days, with a 30-day successful-hunt cooldown and one active hunt at a time.
- Hunters know a broad ninjutsu repertoire, have real Mangekyo implants and open fourth-form Susanoo. Capture AI uses nonlethal restraint and carries the original downed host off-map. Kamui and Kotoamatsukami are excluded.
- Actual abduction opens Rescue the jinchuriki with a 10-day deadline. Visit the marked site and right-click the captive with another colonist to remove the binding and recover the original pawn and beast.
- Expiry kills the original host and transfers the same unique beast into a different missing-nin. That saved enemy vessel can attack again after 15–25 days and return after surviving later retreats. Defeating it releases the original beast. Identities, ownership and deadlines persist through saves.

Preserves 2.0.157 native horizontal research layout. Verified in isolated test worlds; installation does not directly edit formal colony saves.

# 2.0.157 · Eye research layout

Moves the eye progression to the lower-left part of Ninja technology, near basic training. Ocular capacity, tolerance and Hashirama-cell projects sit above it. Chakra theory moves right to leave space. Costs, prerequisites and effects are preserved; scrolling remains native and horizontal.

# 2.0.156 · Ninja technology

Ninja technology uses the original horizontal research canvas. Every node stays within the window height and branches extend rightward with native horizontal scrolling.

Adds a dedicated Ninja technology tab with 42 planned projects plus the preserved Hashirama-cell project. Existing research identities, implants and built facilities remain compatible.

- Chakra facility training gains +15/30/50%; advanced training adds +2/4/6 daily chakra points. Body courses give +15/30/50% speed and +1/2/3 daily body points. All facilities share the same saved pawn budget. Recuperation grants +10/20% chakra recovery outside combat.
- Mystic Palm heals one ordinary injury at half effect without research, one at full effect with understanding, up to three with mastery, and all visible non-permanent injuries with perfection. Perfection costs extra chakra based on healing; it does not restore limbs or cure scars/diseases.
- Eye research progressively gates harvesting and implantation from single tomoe through Rinnegan, without enabling eye manufacturing. Ocular capacity gains +10/20/30%; Mangekyo blindness strain slows by 10/20%, while Eternal Mangekyo immunity remains intact.
- Bookkeeping I–V adds 2–10% gross cash reward before 20% wages. Materials, deposits and separate captive payments are excluded. Negotiation increases goodwill and gives 3/5% purchase discounts; silver exchange stays exactly 5 silver for 9 ryo both ways.
- Intelligence adds one weighted daily commission without bypassing A/S unlocks. Shown enemy equipment, count and advanced eyes match its saved generation plan. Bounty-system research adds 10/20% separate captive hand-in payment, once per identity; capture does not complete kill objectives.
- Away logistics reduces new dispatch durations by 5/10%; team scores remain additive and existing return times are preserved. Tool research extends smoke by 25/40% and flash blindness by 20/40%, with no stun extension.
- Kunai, shuriken, fuma shuriken, smoke and flash bombs have twice their former range and half their former aiming/cooldown times; melee timing is unchanged. Kunai fly straight, shuriken keep spinning. Smoke and flash bombs go into inventory and remain usable without replacing the primary weapon. Legacy equipped bombs move to inventory when the pawn loads onto a map.

Research tier values are cumulative and do not buff enemies. Exit the game before updating and retain save backups.

# 2.0.155 · Disguise recognition and natural combat scheduling

Player Transformation now has a 40-cell range and can target through walls, retaining chakra cost and casting delay. Matching enemy factions clear old attack jobs, remembered targets and turret locks when the disguise finishes. Pending offensive casts aimed at that pawn are cancelled before emission; attacks already emitted still resolve normally. Attacking breaks your own disguise.

Enemy infiltration now starts within 40 cells rather than 32. Both clan and incident-raider controllers prioritize it and yield while casting or approaching. About one third of enemies retain this tactic; others fight normally. Eye detection still requires line of sight within 20 cells.

Enemy offensive ninjutsu starts after 6–10 seconds and then waits 8–12 seconds between casts. Area attacks additionally have a 30–40 second personal cooldown. Offensive starts are spaced 1.5 seconds across the map, with 8 seconds between area starts. Budgets persist in saves and interrupted casts retain their cooldown. Ordinary weapons, infiltration, defensive Susanoo and player abilities are unaffected by this offensive budget.

# 2.0.154 · Enemy transformation infiltration

Some hostile ninja with Transformation observe a colonist 8–32 cells away, pay chakra and complete the casting delay before adopting their appearance and white name. About one third use this tactic, with one attempt per map visit. Their real faction stays hostile and the player cannot control them. Native automatic targeting ignores the disguise and existing turret locks are cleared.

They approach and reveal within 3 cells before attacking; other offensive casts also break the disguise. Awake, sighted, standing player pawns with functional Three-Tomoe Sharingan, Mangekyo, Eternal Mangekyo or Rinnegan can reveal them within 20 cells and clear line of sight, restoring identity and turret recognition. Single/Double Tomoe do not qualify. Existing saves are supported; player-cast Transformation range is unchanged.

# 2.0.153 · Mission roster highlights and transformation rendering

Resource panels show for single-pawn selection and hide for multiple pawns by default. The Chakra settings tab can disable this behavior.

Assigned squad members are highlighted in gold in the caravan dialog. Choosing a destination limits the markers to that task. Human disguises use an isolated visual proxy with copied appearance and apparel, preserving both the original pawn and its rendering state.

# 2.0.152 · Fire escape orders and straight kunai flight

Drafted burning ninja immediately execute direct move orders to fire-free cells instead of merely queueing them. Nearby ground fire triggers directed escape, while native fire damage, physical obstacles and restraint still apply. Kunai fly without spinning, aligned with their trajectory; shuriken retain their spin.

# 2.0.151 · Movement in large fire fields

- Resume the existing movement order, destination and path end mode after elemental counter knockback invalidates its path.
- A burning colony ninja standing in actual ground fire first seeks a reachable landing outside the fire with a safety margin, then resumes vanilla self-extinguishing.
- Reevaluate an already-running self-extinguish job when fire spreads underfoot. Preserve fallback behavior without a reachable escape, while downed or restrained. Bound search work and cache failed searches briefly.
- Both versions compile and pass offline regressions. A separate 1.7 quicktest map covers normal, Susanoo and beast-cloak states under counter hits, Great Fire Annihilation, surrounding ground fire and spreading fire. No player save loaded or modified; the player's complete mod combination remains untested.

# 2.0.150 · Scroll bookcase graphics

- Supply missing vertical and open graphics for every ninjutsu scroll, including existing saved scrolls. Preserve configured graphics and other mods' books.
- Reproduce the old native Book.VerticalGraphic null reference and verify both datasets, all scrolls, and idempotent patch application.
- The latest provided save records recent movement by the affected colonist. The reported movement freeze remains unconfirmed; this graphics fix does not establish its cause.

# 2.0.149 · Assigned squads for elimination sites

- Match exact original pawn identities selected when accepting an elimination mission. Missing members, substitutes and extra unassigned personnel are rejected; order and matching names do not replace identity.
- Pack animals and cargo do not count as extra personnel. Player mechs are checked as combat personnel.
- Guard native caravan, transporter and shuttle entry, existing-map reentry and automatic cell-landing fallback. Odyssey takeoff checks the actual crew before ship capture, preserving the source vessel when rejected.
- Revalidate at arrival. Late rejected pods use the native world-caravan path to retain the original passengers, cargo and shuttle rather than discarding payload.
- Site inspection names the assigned squad; denial reports missing and unassigned members. Saved squad references persist. Pre-roster legacy missions retain compatibility, and off-map missions are unchanged.

# 2.0.148 · Extraction orders and menu correction

- Keep the exact organ ID on the saved Job rather than its temporary menu driver. Fresh execution drivers and queued job reloads resolve the original eye.
- Stale orders reject missing or replaced organs instead of harvesting another eye or duplicating output.
- Correct corrupted Chinese menu text and both format placeholders.
- The reported fire-scene movement freeze remains under investigation pending current official-game logs; this release does not claim to fix it.

# 2.0.147 · Rare Uchiha elites and combat pacing

- Elite Uchiha have a 0.1% chance of two actual Eternal Mangekyo eyes; ordinary Mangekyo remains approximately 5%. Ninja and merchant roles do not gain elite-only eternal rolls. Existing initialized identities never reroll or regenerate eyes.
- Generated enemy Mangekyo uses only Amaterasu and Tsukuyomi, excluding Kamui and Kotoamatsukami. Rare Eternal eyes inherit both permitted techniques. Existing player techniques remain intact.
- Enemy Mangekyo users prioritize a native self-cast of Susanoo when engaging a visible hostile, then offensive techniques. Normal casting eligibility and ocular/chakra costs apply.
- A saved NPC-only 30-second retry limit prevents reopening spam; an active shield is never toggled off or refreshed. Player, prisoner, downed and exiting behavior is preserved.
- Tanto and short ninja sword base melee cooldown is 1.5s. Shuriken aim is 0.7s, ranged cooldown 1.6s, and melee cooldown 1.4s. Damage, prices and artwork remain unchanged.

# 2.0.146 · Earlier eye research and corpse extraction

- Sharingan transplantation follows Complex Furniture (800 base research); Mangekyo follows Microelectronics (2500). Neither requires a multianalyzer; basic Sharingan supports a simple research bench.
- Sharingan fabrication is retired, with its Def ID retained for old bills. Surgery still requires the corresponding physical eye, medicine, research and medical skill.
- Order a colonist to extract a specific left/right eye from a corpse. Ten seconds of nearby work transfers one item into inventory and removes the physical eye. Repeated or stale orders cannot duplicate it.
- Preserve Mangekyo donor identity, side, inherited techniques and wear; retain Rinnegan provenance. Add transplantation of recovered Eternal Mangekyo items.
- Remove obsolete debug wording from normal surgery labels.

# 2.0.145 · Compact missions and training rewards

- Compact offer, dispatch and contract screens; away missions correctly show Claim after return.
- B/A ranks gain escort, work, gathering and delivery missions. Existing offers keep their IDs/requirements; new offers are merged into the same-day board.
- Each surviving participant receives Chakra Control XP once on successful claim: D100, C250, B500, A1000, S2000.
- Only 20% wages remain. Colony net is 80% (rounded down), with no broker fee. Deposits return in full; material rewards do not pay wages.

# 2.0.144 · Mission requirements and additive team scores

- Each offer saves an individual requirement: D0–20, C20–40, B40–60, A60–90 or S100–400. Requirements vary within a rank and never reroll when reopening the UI.
- Colonist scores sum instead of averaging. Selection directly shows requirement, team total, estimated settlement and 50% net cash; the eight-attribute hover and individual letter grades are removed.
- Low scores do not block participation. Cash and materials scale by settlement score/requirement, capped at 100%, rounded down. Meeting the requirement grants the full base reward without the former grade bonus. Existing 20% wages and 30% board commission apply afterward; deposits return in full. Zero-requirement missions count as met.
- Example: score10 versus requirement15 earns two-thirds. A75-ryo bounty settles50, then pays25 to the colony. Two15-score colonists total30.
- Active old saves convert their locked average to a sum once. Already completed old contracts retain their earned settlement.

# 2.0.143 · Bounty quest text-context fix

- Combat sites use the native SiteMaker directly, avoiding the QuestGen-only text rules/constants wrapper when accepting board missions.
- Objective, site parameters, hostile faction, rewards and save structure are unchanged; accepted contracts retain their progress.

# 2.0.142 · Off-map dispatch, capability grades, exchange and scrolls

- Suppress this mod’s implied psytrainers. Existing saved trainers migrate to inert items. Eye-dependent abilities reject unauthorized gain/casting and reconcile on load; Wood Release retains its Hashirama-cell requirement.
- Fix native smoke/flash grenade validation with 0.5-cell forced scatter.
- Delivery: 1 day; gathering and outside work: 2 days; escort: 3 days. Selected original colonists leave and return automatically with their original equipment. Delivery takes physical cargo at departure and returns undelivered cargo on cancellation.
- Six accumulated training values score 100×value/(value+100); Intellectual and Chakra Control score level/20×100. Eight equal weights; team average. S≥80, A≥60, B≥40, otherwise C; injury -10, death caps C. Selection previews grade and 50% net income.
- Native clan trade supports exact 5 silver ↔ 9 copper lots in both directions, unaffected by negotiation. New caravans carry silver; existing caravans use existing stock.
- Ninjutsu scrolls require manual right-click study and existing skill/nature prerequisites. Successfully learning consumes one; interruption keeps progress and the scroll. The established no-chakra taijutsu route is retained.
- Wrapped, scrollable bounty rows prevent long reward text from overflowing.
- RimWorld 1.6/1.7 assemblies supported. No real save edited; offline verification does not establish live compatibility with all third-party mods.

# 2.0.141 · Tailed beast rebirth

- Dead beasts reform for 15 days, then automatically offer their matching quest. Missing home maps or sites defer the quest and retry daily.
- Existing dead, destroyed or missing-reference beast records recover on load. Known corpse death time counts; otherwise the timer starts on migration.
- Resurrecting the original during its countdown cancels rebirth. Once the next incarnation begins, its retired corpse can no longer be revived, but remains ordinary movable loot.
- Incarnation-tagged sites prevent old quests from reclaiming a new beast. Expired rebirth quests may be offered again without duplicates.
- Living beasts in hosts, Chibaku custody, caravans and other maps remain unique and do not reform.

# 2.0.140 · Rescue retirement and bounty commission

- Rescue tasks are removed; outstanding rescues are cancelled without reputation penalties and deposits are fully refunded.
- Grade bonuses enter the gross cash bounty first. Squad wages remove 20% and board commission removes 30%; the colony receives 50%. Deposits and supply rewards are excluded.
- Example without a grade bonus: 260 gross -> 52 wages + 78 commission + 130 colony payout. Fractional Ryo are retained by the board.

# 2.0.139 - Native clan trade and ninja tool balance

One vanilla trade window with physical copper; 2000-coin stacks; full-size spinning projectiles; fixed tool prices, rank-gated stock, three endgame melee effects, and single-use tactical tools directly from inventory. See the Chinese balance notes for the full numeric table.

---

# 2.0.138 - Elimination contracts require kills

- Escort and external work now dispatch selected colonists off map for 3 and 2 days respectively. They return automatically with their gear and inventory. Active old work/escort contracts migrate too; abandoning recalls the original pawns.
- No new capture contracts. The B-rank capture slot now offers ninja elimination; twelve daily offers remain.
- Only actual registered target deaths complete elimination. No captive handover or body delivery is required.
- Ninjutsu deals normal lethal damage by default. The first upgrade migrates the old forced-knockout setting to off. Right-click capture of surviving downed pawns and transport of the original captive remain available; optional nonlethal mode can be enabled manually.
- Existing capture contracts migrate to elimination with the original targets, squad, deposit and deadline. Living captives no longer satisfy completion; release carried targets before attacking them.
- Grading uses speed, injuries and squad casualties. Fast injury-free completion still earns S and a 40% bonus.
- Hidden clans and explicit board caravan calls are preserved. Restart the game after updating.

---

# 2.0.137 - Accepted kill contracts and hidden clans

Legacy accepted elimination contracts now accept living captured targets. Down a target with ninjutsu, right-click Capture, bring every surviving captive back and hand them over at the bounty board. Mixed deaths and captures count; release invalidates capture completion and a reward cannot be claimed twice. Modern elimination contracts now also hand over actual captives. The three main clans remain visible; nine additional clans use native hidden factions with no newly generated settlements, while explicit board calls still dispatch their caravans. Hidden-clan A/S access uses board trust. Existing settlements and pawn identities are preserved. Native offline tests do not establish full live-save compatibility.

---

# 2.0.136 - Direct ryo trade, right-click compatibility and faction defaults

Adds a dedicated caravan trade order independent of vanilla silver eligibility. Capture uses the native isolated 1.7 menu provider. Only Uchiha, Uzumaki and Senju are enabled by default; the other nine factions remain optional, settlement weight is reduced, and existing factions are preserved. Daily issuers use actual surviving world factions. Fixes the reported ninja pawn, internal hediff, board, unique weapon and grenade definition errors. Native offline menu and save tests do not establish compatibility with every active mod or resolve every Selector exception; restart and retest the original save.

---

# 2.0.135 - Missions, ninja equipment, factions and Ichiraku food

Adds twelve daily rotating contracts, registered squads, faction-gated A/S missions, global high-rank cooldowns, S/A/B/C grades, mixed rewards, failure costs and paid ninja support. Nine craftable food specialties are sold by ninja caravans; vanilla berries substitute red beans, with no new crop. Includes tools, real-item summoning books, eight traditions/twelve political factions, ocular hierarchy, one-day target control immunity and preserved Chibaku diplomacy. Full-game combat balance and every third-party item are not verified.

### 2.0.134 · Bounty board and ninja clans

- Build a bounty board under Misc (80 wood, 30 steel) to accept and turn in contracts, collect rewards, call clan caravans and browse arrived merchants.
- Shared daily offers: D/C/B/A/S supply contracts and C/B/A/S combat bounties; at most three open contracts. Supplies consume real reachable goods. Combat contracts create a world-map camp, track only the named targets and pay once at a board after every target is defeated. See each contract for its deadline and reward.
- Earn physical ryo, stacking to 1,000: one coin at 1, a pile at 2-99, several piles at 100-299, an open purse at 300-699, and an open full treasure chest at 700-1,000. Both map and inventory graphics change with stack size.
- Adds the Uchiha, Uzumaki and Senju clans, each with ninja, veterans and traders. Existing saves receive missing clans once; existing or defeated clans are not duplicated or resurrected.
- Uchiha stock emphasizes fire and lightning; Uzumaki clones, Rasengan and sealing; Senju earth, water, healing and sage training. All sell basic introductory scrolls.
- Calling a caravan costs 50 ryo after a successful arrival, with a three-day cooldown per clan and map. Walking caravans cannot arrive on vacuum or pocket maps such as Kamui. Use the board or speak to the trader to buy real caravan stock with reachable, unforbidden ryo on that map. Other factions retain normal trading.
- Clan members receive actual chakra, learned techniques and combat casting AI. Some Uchiha have Sharingan, with rare veterans using stronger ocular techniques. Friendly caravans keep their duties and cast only in combat.
- Contracts, target deaths, claimed rewards, merchant inventory and call cooldowns persist through saving and loading. Rebuilding a board or reopening a trade window does not refresh rewards or goods.

Includes the 2.0.132 Kamui exit and 2.0.133 Susanoo direction/speed fixes.

---

### 2.0.133
- Corrected the Susanoo sweep from the actual blade-edge orientation. The cutting edge leads the motion, afterimages follow, and mid-swing still points at the target heading.
- Reduced the swing from 36 to 24 ticks (0.6 to 0.4 seconds) and impact wind-up from 20 to 12 ticks (about 0.33 to 0.2 seconds), matching the midpoint of the swing.
- Perfect-form damage advances every 3 ticks instead of 6. The 19-step flight now takes 54 instead of 108 ticks (0.9 instead of 1.8 seconds), with continued travel and gradual fading over the last 18 ticks. Visuals and damage share the same timing.
- Accelerated the expanding fan explosions: perfect form bursts at attack ticks 22/34/46/58/70; fourth form at 16/19/22/25, leaving ground ash.
- Attacks already in a save retain their original travel timing and complete without repeat hits.
- Includes the 2.0.132 Kamui fix: selected corpses, pawns and items can leave the dimension for the external return point. Custom resource costs and eye strain apply after successful transfer.
- Both builds and the complete offline native-path regression suite are checked; no game launch, save change or Workshop upload.


---

### 2.0.132
- Fixed Kamui Transport being unable to send other targets out from inside the dimension. The skill now routes by the caster's map: absorb from outside, or export one selected target from inside.
- Inside Kamui, select a pawn, animal, corpse or ground item to send it near the caster's recorded external return point. Newly created items and corpses from deaths inside are supported without a captured-list requirement.
- Self-targeting retains normal travel. Outside absorption, outside batch release and maintained portal behavior are preserved.
- Only successful transfer removes the selected target's captured/return records; the caster's own return point stays intact. Failed movement preserves cargo and records without spending extra ocular power, normal/beast chakra or eye strain. Successful transfer pays the normal cost once.
- Updated Chinese/English descriptions and export success/failure messages. Mangekyo and inherited-Kamui Rinnegan share the route.
- Verified with both builds, actual ability entry and full offline regression, plus package/install parity. No live game, save changes or Workshop upload.


---

### 2.0.131
- Fixed corpse targeting for Kamui Transport. The original corpse object, dead pawn, equipment and references are preserved during transfer, without duplication or revival.
- Fixed immediate damage to the selected target. Native hit rolls, experience and cooldown remain; primary damage is applied when the slash arrives, and Perfect target damage follows the actual travelling wave.
- Sword swings last 36 ticks (0.6 seconds), up from 22, with damage launch moved to tick 20 to stay aligned with the swing.
- Base Susanoo damage is 2.5 times its previous value. Unclaimed walls are included in sector collision. Intact walls block the wave; walls destroyed by the attack no longer freeze its later fronts.
- The Perfect pressure band is 2.25 times wider and travels through its real 20-cell reach for 108 ticks (1.8 seconds). It continues forward while fading over the final 36 ticks.
- Perfect explosions follow in five batches at attack ticks 40, 64, 88, 112 and 136. The legged form retains four batches at ticks 28, 34, 40 and 46. Ash, per-swing deduplication and friendly protection remain.
- Previous flame stage limits, majestic bonuses and all artwork are preserved.
- Verified with 1.6/1.7 builds, native offline regression, vanilla wall damage, package/install consistency and browser preview. No live game or save changes.


---

### 2.0.130
- Denser transformation fire: 25% wider fine tips, stronger opacity and more edge coverage, retaining the short height.
- Perfect slashes now send an expanding curved shockwave instead of three straight trails. Four explosion fronts for the legged form and five for Perfect spread outward across the full fan. One wave cut and one explosion per target per swing, with friendly protection and wall blocking.
- Area attacks leave cleanable vanilla ash on at most 24 cells per swing, without propagation.
- Persistent rising violet fire is limited to ribs, skeleton and flesh forms. Armor, legged, perfect and all majestic forms use clear artwork. Existing transformation animations remain, with short tips at 40% of their previous height.
- Majestic attire exceeds the same beast's normal full manifestation: final outgoing external damage x2 for melee, curved shockwaves, explosions, ninjutsu, beast bombs and species attacks; movement x7, exceeding cloak x6.
- Incoming external damage is halved before beast chakra and Susanoo shield absorption, doubling effective durability without raising capacity or refilling losses. Dismissal, lost eligibility or empty beast chakra removes the bonuses immediately. In-flight attacks use the mode active when they hit.
- Corrected Kurama's rear anatomy: the tail fan occludes the front-side forearms and hands, and ears show golden outer backs. Body and nine hip-rooted tails remain a complete integrated sprite.
- Verified with 1.6/1.7 builds, native offline regression, texture/package/install consistency and browser preview. No live game or save changes.

---

### 2.0.129
- Fine rising violet fire runs throughout wrapping, expansion, silhouette morphing and solidification with dense coverage and soft edges. Formation tips retain their height at 30% of their previous width.
- Kurama uses complete integrated golden bipedal artwork with nine tails rooted at the rear sacrum, behind the arms and armor. Front, rear and side images contain the body and tails together; west mirrors east.
- Removed detached-tail artwork and assembly rendering.
- Preserves prior Susanoo combat, beast capacity and Kamui fixes.
- Verified through 1.6/1.7 builds, native offline regression, package/install consistency and browser preview. No live game or save changes.

---

### 2.0.128: Upward-burning violet flames from the supplied reference
- Rebuilt stable fire on all Susanoo forms and Majestic beasts as long vertical tongues that rise, grow, change shape and dissipate. Removed sine-wave ripples and white specular flashes.
- A continuous violet core underlies a connected animated flame mesh with upward tips and a soft boundary. Body artwork, armor and tails stay anchored. No additional particle Things.
- One procedural texture is shared across characters and updates every three game ticks. Filled coverage remains between tongues. Combat, independent transformations, Kurama's nine hip-rooted tails and Kamui rules retain their 2.0.127 behavior.
- Both 1.6/1.7 effect assemblies built; 4648 native offline checks passed. Four new checks cover upward flow, vertically elongated tongues, saturated violet color and continuous coverage. Direction-alignment error is 0.0163 upward, 0.1341 stationary, 0.2497 downward and 0.3819 sideways; lower is better. All 347 existing texture files retain their bytes.
- Browser preview follows the native algorithm with corrected vertical coordinates. Export includes five seconds of stable burning after formation. Reference review covers key frames in the supplied 10:18–10:23 segment, not the entire video.
- Native checks retain fixture boundaries; the browser is an animation preview. Live-game visuals and frame rate remain unverified. 2.0.127 rollback retained; no save edits or Workshop upload.


---

### 2.0.127: Stage-specific Susanoo waves and Majestic Attire
- Six melee ranges are 4/6/8/10/14/20 cells with 36/46/56/66/76/84 degree sectors. Native melee hits the primary target; area impacts follow 12 ticks later with ally protection, wall occlusion, dust and knockback.
- Fourth form follows its cleave with a 3.6-cell blast 8 ticks later. Perfect sends three thin purple crescent waves through successive path segments over 36 ticks, reaching up to 20 cells before 4.5-cell end blasts. Connected soft meshes replace filled fan graphics. Multi-cell buildings and overlapping lanes/blasts are deduplicated; opaque walls block travel and blast lines.
- An active Perfect Susanoo can add Majestic Attire to a fully bonded, manifested real sealed beast with chakra. Purple flames spread from the beast torso into its own tails and limbs; armor resolves in 4.5 seconds. Losing manifestation, chakra or Perfect dismisses it. Repeated activation never refills shields. State and animation timing persist.
- 27 authored front/right/rear body sprites plus one independent tail sprite cover all nine beasts in both game versions; left mirrors right. Kurama uses a golden chakra body with black markings, stands upright on two hind legs with two arms down, and has nine armored tails rooted at the rear hips. No idle weapons.
- Dense full-body purple fire with stationary evolving texture follows each directional alpha silhouette with a soft edge. Expanded cocoons map directly into the destination silhouette without random crossing-center collapse. All previous Susanoo and beast PNG bytes remain intact.
- Four 1.6/1.7 assemblies built; 4644 native-assembly offline checks passed, including 80 Susanoo combat, 158 new-feature and 627 six-stage checks. Native geometry/state/Scribe/Harmony are covered; path, damage recording, DLC and host lookup endpoints use fixtures. Browser animation is a preview, not live game footage. In-game combat and frame rate remain unverified.
- Retains the 2.0.126 rollback archive and all earlier chakra shielding, Kamui isolation and portal fixes. No player save edits or Workshop upload.


---

### 2.0.126: Long Susanoo slashes, beast shields and Kamui isolation
- Ordinary Susanoo melee reach is now 4/6/8/10/14/16 cells. Fourth form reaches 14 cells, Perfect 16. A 60-degree long cone spans about 16 cells at Perfect's far edge, retaining wall occlusion and ally protection.
- The sword starts immediately; area damage, dust and knockback resolve after 12 game ticks (0.2 seconds). Each impact runs once with at most 12 dust flecks. Form change, dismissal, downing, death or map transfer cancels it. Pending impacts persist with their original due tick across saves.
- Fixed pocket-map exit AI repeatedly selecting an unusable Kamui portal. Unauthorized, captive, closed or unsustainable gates create no EnterPortal job. Valid same-faction travel and other native portals remain usable.
- Fixed early player-faction access in two generation hooks. Bloodlines identify player pawns through their faction definition; rare Sharingan NPC generation reads the nullable cached player faction and skips when unavailable.
- As confirmed, every bond stage receives a fixed +1500 capacity for One through Eight Tails and +2000 for Nine Tails, applied after existing multipliers. Fully bonded Kurama increases from 10000 to 12000. Fully bonded One through Eight Tails now have 2700/2500/2300/2900/2800/2400/2200/5100 capacity. Legacy reserves gain that bonus once while retaining their previous missing amount; reloading never repeats the bonus.
- Active cloaks and full manifestation absorb one point of attack damage per point of beast chakra before Susanoo or the body. Personal chakra is not spent. Exhaustion removes the cloak. Already-negated attacks from Kamui intangibility or automatic Shinra protection do not consume the reserve.
- Assaults and deaths inside Kamui cannot change world goodwill or directly change world faction relations. Attacked factions gain map-local hostility and retaliation targets, saved with the map; it does not extend outside. Outside combat and nested outside damage still update real goodwill, and exception finalizers restore the correct context.
- Four 1.6/1.7 assemblies compiled; 4478 native-assembly offline checks passed, including 38 generation/beast checks, 44 portal-selection checks, 19 isolation checks and 72 Susanoo combat checks. Path endpoints, damage application, DLC/quest queries and destruction use fixtures. Live game combat, retaliation AI, appearance and frame rate remain unverified.
- Existing artwork retains its bytes. Independent transformations, unarmed body sprites and the attack-only separate sword remain. Installed locally with 2.0.125 rollback archive retained; no player save edits or Workshop upload.

---

### 2.0.125: Susanoo melee blade, shields and size
- Lowered the upper-body sprites in all four directions. Fourth form draw size increases from 4.45 to 6.7, Perfect from 5.4 to 8.6; pilot anchors follow the native scale.
- Doubled six-stage shields to 360/600/1200/1600/2000/2400. Legacy active shields migrate once at the same remaining proportion; changing form retains accumulated damage.
- Actual ordinary melee reach is 2.4/3/3.8/4.8/6.2/8 cells. The approach toil stops at valid reach and uses its native attack callback. Walls block reach, while native hit chance, dodge, cooldown and armor remain relevant. Shared ability ranges are untouched.
- Primary strike base damage floors are 35/65/110/180/280/420, with building multipliers 2/3/4/5/6/8. Perfect has a default 3360 building damage floor before the original damage type and game mechanics. Stronger original attacks, supplemental damage and attribution are preserved.
- Connected hits add a 90-degree forward cone at 65% of that form's damage floor. Buildings retain the multiplier; multi-cell targets are deduplicated. The primary target, allies and clone-protected targets are excluded from secondary damage; walls occlude it. Surviving enemies are pushed up to 1/1/2/2/3/4 cells with native obstruction checks.
- Built-in imagegen created a separate original 2172x724 RGBA purple chakra sword, copied without pixel edits to both game versions. Four-direction hand anchors drive a 22-tick swing with two faint trailing poses. It is absent while idle and stops on dismissal, downing, death, form change or leaving the map. Dust is capped at 12 flecks per attack, with no persistent attack emitter.
- All 24 body sprites remain unarmed and every pre-existing PNG is byte-identical. Independent selected-form transformations and the restored rising, curling flames remain.
- Four assemblies compiled and 4368 native-assembly offline checks passed, including 627 stage checks and 63 new combat checks. Verified reach, obstruction, native attack toil, damage iterator, building HP calculation, cone selection and bounded visual events. DLC, presentation, path endpoint, destruction and knockback endpoint use fixtures. Live game visuals, combat and frame rate remain unverified.
- Installed locally; 2.0.124 archive retained for rollback. No save edits or Workshop upload.

---

### 2.0.124: Fully armored fourth form and restored flame effect
- Redrawn all four fourth-form directions with complete tengu armor: torso, abdomen, shoulders, arms, gauntlets, waist skirt, thighs, knees, shins and boots. This form is wingless and unarmed; Perfect retains its wings.
- Rear artwork shows helmet back plates, dorsal gauntlets and boot heels. Original RGBA PNGs are copied without pixel edits. Native image aspect, pilot anchors and directional flame silhouettes follow the new armor artwork.
- Restored the requested 2.0.122 rising, curling, flickering flame effect. The experimental single-blob effect is removed. Each form still plays independently without replaying lower stages or repairing shield damage.
- Updated bilingual form names/descriptions and removed obsolete sequential-replay wording. The other 20 Susanoo sprites and all unrelated artwork retain their existing bytes.
- Four 1.6/1.7 assemblies compiled; 4298 native-assembly offline checks passed, including 620 Susanoo checks. Local preview shows the four armored views and restored flame effect. In-game occlusion, pilot alignment and frame rate remain unverified. No save edits or Workshop upload.

---

### 2.0.122: Independent violet-fire transformations and rear anatomy
- Each chosen form starts its own 150/174/198/222/246/270 tick animation (2.5–4.5 seconds at normal speed). Activation and form switching select the destination directly without replaying lower forms.
- Dense violet fire wraps the caster, expands, morphs toward the actual alpha silhouette of that form/direction, then resolves across the whole body. All 24 silhouettes drive the procedural flame mesh. There is no bottom-to-top texture wipe. Flames rise, curl and flicker with an irregular perimeter; a dedicated RGBA fire wisp was created with built-in imagegen.
- Redrawn dorsal fists for all six rear views and rebuilt Perfect rear wing roots and feather overlap. All forms stay unarmed. Front, left, right and icon sprites remain byte-identical to 2.0.121.
- Damage carries across direct form switches. Repeated selection of the same form cannot restart the timer or repair the shield. Native progress saving and cancellation cleanup remain compatible, including old partial transitions.
- The standalone local preview supports individual forms/directions, scrubbing and WebM export. It is an art/animation preview, not game footage.
- Four 1.6/1.7 assemblies compiled; 4298 native-assembly offline checks passed, including 620 Susanoo checks. Live opacity, occlusion, frame rate and pilot alignment remain unverified. No player saves changed or Workshop upload.

---

### 2.0.121: Unarmed Susanoo artwork and directional corrections
- Visually reviewed and edited all 24 sprites across six stages and four directions using built-in imagegen. Every form is empty-handed. Swords, bows, arrows, strings, hilts, scabbards and weapon fragments are removed.
- Reposed both arms with natural elbows/wrists and empty closed fists. Initial front ribs use a sternum, while the rear has scapulae and a dorsal spine. Rear views show backs of heads/bodies and heels; side views have clearer profile silhouettes.
- Each form retains its skeleton, flesh, tengu armor, legs or wings. Existing timed transformations and mastered-form selection remain. Ability icons and historical texture aliases also use the unarmed artwork.
- Original RGBA PNGs are copied without pixel edits. Rendering preserves native image aspect, preventing portrait legged sprites from widening. Pilot anchors follow the new directional layouts. Preview URLs use a version parameter to avoid stale browser images.
- Four assemblies compiled for 1.6/1.7; all 3883 native-assembly offline checks passed. Existing 205 stage checks also verify directional texture/aspect metadata. Sprite semantics were reviewed visually, not inferred from automated file checks.
- The preview loaded all 24 new images. In-game opacity, occlusion and pilot alignment remain unverified. Other art and player saves are preserved. No Workshop upload.

---

### 2.0.120: Six Susanoo forms, four directions and gradual transformations
- Six forms: initial ribs/arms, skeleton, flesh, tengu armor, legged body and the perfect armored winged warrior.
- Built-in imagegen produced 24 original 1254x1254 RGBA sprites. Every form has independently drawn front, left, right and rear views. Both game versions use them; historical texture paths remain compatible aliases.
- Activation forms ribs first and grows through all mastered layers. Each phase lasts 90 game ticks, about 1.5 seconds at normal speed; the full sequence takes about 9 seconds after cast warmup. Continuous alpha, flowing chakra, layered transitions and wing unfolding follow the selected direction.
- Existing Eternal Mangekyo/Rinnegan access remains. Forms unlock on days 0/2/10/16/23/30 after awakening. The active Susanoo form command chooses mastered forms or dismisses. Enter complete Susanoo in developer tools unlocks and plays the full sequence. Existing active-form DefNames remain compatible.
- Base shields: 180/300/600/800/1000/1200. Ordinary attack factors: 1.3/1.7/3.7/5.2/7.0/9.1. Transitions retain accumulated damage; a weaker shield collapses if existing damage exceeds its capacity. No repair or stacked shells from switching.
- The real pilot visibly rises into the direction-specific head from the legged form, with matching Kamui eye effects. World cells/pathing are unchanged. Dismissal, incapacitation, death and shield break stop the shell. Partial transformations persist across saves.
- Four assemblies compiled for 1.6/1.7. All 3883 native-assembly offline checks passed, including 205 focused checks. Selected UI/health notifications and map execution use fixtures. All 24 sprites loaded in the local preview. In-game transparency, occlusion and pilot alignment remain unverified.
- Other artwork and player saves are preserved. No Workshop upload.

---

### 2.0.119: Approach close-range targets and complete Susanoo debug action
- Selecting an out-of-range target for close ninjutsu, taijutsu, seals or contact rushes such as Chidori, Raikiri and Night Guy now orders movement into effective casting range before the original cast job.
- Uses current native range and line of sight, recalculates for moving targets and stops when targets disappear or no path exists. Arrival rechecks target, resources and casting conditions. Approach starts no warmup, cast payment or cooldown.
- Developer actions > Ninjutsu and the Ninja parameter panel now include Enter complete Susanoo. Select a pawn with Eternal Mangekyo or Rinnegan to enter the complete form, replace lesser active shells, refill ocular power and retain maximum growth across saves.
- Both supported versions compiled; 3678 native-assembly offline checks passed, including 42 for this update. Path execution and selected UI/health notifications use fixtures. No in-game movement or animation verification.
- All 2.0.118 artwork is preserved. No player-save edits or Workshop upload.

---

### 2.0.118: Two through Eight Tails artwork redraw
- Redrew Matatabi, Isobu, Son Goku, Kokuo, Saiken, Chomei and Gyuki from the supplied references: 21 transparent front, right-profile and rear sprites. RimWorld mirrors east for west.
- Unified crisp outlines and cel shading, preserving beast anatomy, palette and tail count, including Gyuki's muscular bull torso and eight suction-cup tentacles.
- Corrected rear-view foot orientation to show heels and hocks. Kokuo has a smooth rounded dolphin muzzle based on the updated reference.
- Existing draw sizes, abilities, balance and save identifiers are preserved. Shukaku, Kurama and Kurama chakra animation are unchanged.
- Checked transparency, all 63 content copies and package/install parity. Source, assemblies and gameplay definitions remain byte-identical.
- Synced local installation. In-game turning, scale and lighting remain untested. No game launch, save edits or Workshop upload.

---

### 2.0.117: Kamui casting eye and target effects
- Kamui preparation now shows a small red-black spiral at the caster's eye, with a brief fading pulse after successful use. Native eye wound anchors are preferred, with facing-aware fallback offsets. Back-facing or hidden-side eyes do not glow through the head.
- Transport and spatial-warp preparation gather dark purple spirals around the moving target. Successful movement leaves an inward collapse at the source and an outward opening at arrival. Self travel, release and portal transit also show short endpoint effects.
- Spatial-warp hits add a faster contracting tear spiral. Existing damage, vision strain, ocular costs and immediate transfer timing remain unchanged.
- Opening and manually closing portals also trigger the owner's eye pulse; ordinary portal travelers do not receive an eye effect.
- Interrupted preparation stops immediately. Other effects fade within roughly half a second to under one second. These are bounded transient drawing lists, without spawned entities or additional gameplay statuses; map removal clears their meshes.
- Arrival effects reject a just-teleported pawn's stale old-map tween position.
- Both versions compiled; 3636 native-assembly offline checks and 134 Edo regressions passed. Coverage includes native warmup/render hooks, moving targets, interruptions, actual transfer endpoint effects, failed-transfer silence, facing, bounded collapse geometry and expiry.
- Local installation and archives only. Actual eye placement and visuals remain untested in-game; native spawn/render-position boundaries use fixtures. No player-save changes or Workshop upload.

---

### 2.0.116: Kamui submenu, chosen portal placement and leftover entities
- Added Mangekyo > Kamui, containing all Kamui skills and both arrival-mark commands. Mark commands no longer occupy standalone pawn gizmos. Original cooldown/disabled states and ability input are retained.
- Place a portal on an exact clear, standable tile within 24.9 cells. Occupied tiles, walls and existing portals are rejected. Outside placement connects to the friendly Kamui arrival; inside placement connects to the remembered return position. An active pair can be closed directly from the submenu.
- Fixed the actual cause of closed-but-selectable gates: the old definition marked them non-destroyable, so native deletion refused to remove them. Scripted deletion now succeeds while gates and sigils remain without hit points, untargetable and non-deconstructible.
- Unlinked old gates are cleaned every 120 ticks after unpausing. Loading also removes stale arrival sigils that no longer match the saved landing positions. No manual save editing is required.
- Dedicated transparent ground-seal geometry replaces the borrowed Flying Raijin icon: fine double rings, three inward hooks and angular seal glyphs, within one tile. Friendly seals are teal; target seals are vermilion. Re-mark or select to remove.
- Constant 21C, the one-tile spinning opening and the 100 ocular-power-per-pair-per-day cost remain.
- Both versions compiled; 3562 native-assembly offline checks and 134 Edo regressions passed. New checks cover submenu ownership/status/closure, exact placement, legacy gate cleanup, seal geometry and actual native Thing.Destroy, including reproduction of the previous non-destroyable defect.
- Local installation and archives only. Actual in-game UI/visuals remain untested; font measurement, icon loading and native map spawn boundaries use fixtures. No player-save changes or Workshop upload.

---

### 2.0.115: Kamui portal and arrival-mark corrections; definition errors
- Portals now fit inside one tile. A pinpoint spins open over 75 ticks into a dark purple vortex with black curved streaks, replacing the large bright purple disc.
- Closing disables both endpoints and clears their meshes before removal. Despawning also releases the visual cache.
- Arrival points are now selectable ground sigils, placed like Flying Raijin marks. Select a friendly Kamui user inside the dimension, choose Mark friendly/target arrival, then click a floor tile. Mark again to replace the old sigil; select a sigil to remove it.
- New dimensions have no visible preset rings. Unmarked travelers use a safe fallback so the first user can enter and place marks. Existing saved arrival coordinates become removable sigils. Moving the friendly mark also moves the inside portal.
- Constant 21C, two-way travel and the 100 ocular-power-per-pair-per-day cost remain.
- Added the missing beast-control description in both languages. Temporary Edo coffins and ritual anchors are now nonflammable, resolving their no-hitpoints/flammability conflict.
- Renamed all 11 beast-ball projectile definitions so they no longer end in digits. Legacy save definitions, numeric IDs and individual/list references migrate on load. Damage, radius, speed and other projectile properties are unchanged.
- Both versions compiled; 3532 native-assembly offline checks and 134 Edo regressions passed, including geometry bounds/opening/cleanup, marker replacement/removal/persistence and legacy projectile migration.
- Local installation and archives only; actual in-game visuals remain untested. No player-save changes or Workshop upload.

---

### 2.0.114: Kamui arrival markers, constant temperature and two-way portals
- Merged dimensional self travel into Kamui: Transport. Target yourself to enter and yourself again to return; other targets are absorbed. The separate legacy travel button is hidden and removed from existing pawns.
- Added separate green friendly and orange target arrival markers. The caster and same-faction pawns use green; other absorbed targets use orange. Occupied cells use nearby safe space. Select a friendly Kamui user inside the dimension to reposition either marker. Both positions persist through saves, including upgraded existing maps.
- The dimension is always 21 degrees Celsius. Native outdoor, seasonal, room and cell-air temperature interfaces are fixed; heating and cooling cannot change the dimension. Other maps remain unchanged.
- Added Kamui: Portal. Cast once to open a two-way pair linking the outside world and the friendly Kamui arrival area, then cast again to close. An outside caster opens the entrance nearby; an inside caster uses the remembered return map and position.
- Same-faction colonists can right-click and walk through without Kamui, or be chosen from the portal command. They arrive near the friendly marker and can return through the other endpoint. Hostiles and prisoners cannot use it to escape. Moving the friendly marker moves the inside endpoint.
- Each pair consumes about 100 ocular power per 60000-tick game day, charged once for both endpoints. Partial intervals are settled on manual closure; reloads do not duplicate payments. Normal personal ocular regeneration still applies.
- Insufficient power, caster death/loss of Kamui, endpoint loss or map loss closes both ends without deleting inhabitants or the dimension. Animated spiral geometry twists radially, expands on opening and contracts during transit.
- Both versions compiled; 3348 offline checks, 134 Edo regressions and 591 package checks passed. Checks cover identity, marker saves, native thermal interfaces, two-way transit/billing/reload/closure and animated mesh geometry. Native spawn/render boundaries use fixtures; actual walking and visuals have not been tested in-game.
- Local installation and archives only. No player-save changes or Workshop upload.

---

### 2.0.113: Persistent Kamui dimension and combat fixes
- Added a shared 60x60 stone Kamui map, generated on first use and saved natively. Absorbed people, animals and items retain their actual identities. Inhabitants keep living and fighting and still need food.
- Added Kamui: Dimensional Travel for ocular users who possess or inherited Kamui. Cast again to return to the entry location. Blocked cells use a safe arrival location; missing source maps fall back to a surviving home or normal map. No outside map means travel is refused.
- Edges, caravans, transport pods and gravships cannot provide ordinary escape. There is no walkable portal. Kamui release retrieves absorbed targets, excluding voluntary visitors and later constructions. Carried or contained items must first be dropped.
- The dimension persists when an ocular user dies or loses the eye. Legacy eye inventories migrate during normal gameplay. Full maps and failed transfers preserve original objects. Cargo is saved as references rather than duplicate pawns/items.
- Fireballs can pass stronger residual water from the caster or the same faction, producing steam without destroying friendly water. Opposing water fields, physical water walls and genuine interception retain their rules. Flight speed is unchanged.
- Individual clone draft orders survive periodic synchronization and are saved. Explicit later source toggles still command the squad. Shadow, water and wood clones no longer automatically undraft while idle.
- Tengai Shinsei uses the Chibaku Tensei boulder material, preserving descent, size, damage and radius. Existing texture files are unchanged.
- Both versions compiled. 3302 offline checks, 134 Edo regressions and 591 package checks passed, including identity, native reference saves, migration, rollback, native exit/caravan/pod guards, drafting and elemental contests. Fixtures substitute spawn/render boundaries; full map generation was not executed and still needs in-game confirmation.
- Local installation and release archives only. No game launch, player-save changes or Workshop upload.

---

### 2.0.112: Natural and ninjutsu water support for Water Clone
- Summoning, nearby spawning, walking/teleport destinations and water-loss survival now share a single water predicate. Native lakes, rivers, oceans and valid water-ninjutsu fields work, including water created over dry terrain.
- Added compatibility for clearly named shallow/deep modded water without native water tags. Waterproof flooring and mere wetness are not water sources.
- New or converted water fields immediately refresh the water-only navigation cache. Bulk scans reuse the field component and avoid per-cell temporary allocations. Expired fields stop supporting summoning and movement, retaining water-loss dissolution rules.
- Failure reasons distinguish caster state, terrain, chakra, active casting and lack of an empty water spawn tile. Terrain failures include the actual terrain label.
- Both game versions compiled. 3248 offline interface, real summon/button-component, spawn-space, new-water navigation, expiry and existing combat regressions passed, plus 134 Edo and 591 package checks. Native render/damage sinks were substituted; water eligibility and field logic run in production code. No game launch, player-save edits or Workshop upload. The reported grey button requires confirmation in the actual game after restart.

---

### 2.0.111: Impact areas, transformation rendering and long-range water/fire fixes
- All beast bombs now deal three times their 2.0.110 damage. Blast radii, range, cooldown and cost are unchanged. Burst shots retain one-third single-shot damage: Kurama single 30000, each burst shot 10000.
- Odama Rasengan adds a circular impact area at 60% impact damage and a forward 90-degree sector at 45%. Their union uses the larger hit once per object, including large buildings, and excludes the caster and already-hit primary target. Area uses existing range growth and obstruction checks.
- Fixed invisible human disguises by preparing body render requests and matrices before drawing, including clothes/headgear, and restoring the real target's state even on exceptions. Opacity follows the caster.
- Great Fire Annihilation checks solid tall structures and closed doors rather than vegetation/low-cover visibility. Actual walls and elemental contests remain effective.
- Great Waterfall and Water Shockwave now render their accepted footprints as continuous batched water surfaces. Removed sparse degree-stepped arcs and detached crescent ends. Moving annulus scanning remains complete beyond the vanilla radial table, and cleared water obstructions can release old clipping. Added saved obstruction metadata.
- Great Fireball travel speed increased from 24 to 72; damage, radius and charge time unchanged. The prior +3 borrowed-chakra cast levels remain intact.
- Both game versions compiled. 3233 offline resource, real target selection, render sequence, far-range geometry, compatibility and save checks, 134 Edo regressions and 591 package/reference checks passed. Render/damage sinks were substituted: no game launch, player-save edits or live combat/visual verification. No Workshop upload.

---

### 2.0.110: Borrowed beast chakra grants +3 ninjutsu cast levels
- A living, genuine jinchuriki borrowing usable beast chakra casts ninjutsu three levels above its selected/learned base tier: levels 1-5 become 4-8. Level-five Great Fire Annihilation therefore uses level-eight effects.
- The saved selection and learned mastery remain unchanged. Menus and details show the effective level. This temporary bonus does not teach unknown arts.
- Added level 6-8 power/range coefficients, scaling fireball size/radius, volley size, wall thickness, medical wound count and existing mastery-dependent charge speed. Level-eight Earth Wall has eight layers; individual wall durability remains unchanged.
- Accepted casts retain their level through payment and delayed effects, including stored projectiles, elemental fronts, lightning pulses/cages/Kirin and formed Rasengan. Using the final reserve or switching borrowing off does not downgrade an already accepted cast. Saved pending effects retain the metadata.
- New casts lose the bonus when borrowing is off or beast chakra is empty, recharging, suppressed or rampaging. Cosmetic cloak clones are not genuine hosts. Taijutsu and ocular arts receive no ninjutsu level bonus. Resource payment retains beast-first rules.
- Both game versions compiled. 3198 native/resource/save/compatibility checks, 134 Edo regressions and 591 package/reference checks passed. No game launch, player-save edits or Workshop upload; live combat/UI remain unverified.

---

### 2.0.109: Uzumaki red hair and clan storyteller portraits
- Qinglan now has distinctive deep-crimson Uzumaki hair while retaining her face, scroll and green/cream outfit. Fuyun now wears classical Japanese Senju-inspired kosode, haori, obi and hakama. Chijin and all storyteller pacing remain unchanged.
- Added an independent inheritable Uzumaki Red Hair gene using native hair-color rules. It conflicts with other genetic hair colors and has zero complexity, metabolism and archite cost. It adds no combat/chakra bonuses and has no random-generation weight.
- The Uzumaki Clan preset now includes both the bloodline and red-hair genes, including the Fallen Clan origin. Uchiha and Senju presets receive no forced red hair. Bloodline exclusion remains intact.
- New or reapplied Uzumaki presets receive the gene. Existing pawn gene lists are saved in the game and are not forcibly migrated; the new gene can be added through gene editing when desired.
- Both RimWorld versions and English/Simplified Chinese updated. 1092 native-shape, color, exclusion, origin and save checks plus 591 package/reference checks passed. C# sources and assemblies are unchanged from 2.0.108. No game launch or player-save edits; live hair rendering and selection-page appearance remain unverified.
- Portraits were edited with built-in imagegen and retain RGBA transparency. Prompt provenance is included.

---

### 2.0.108: Clan xenotypes, ninja origins and storytellers
- Added inheritable Uchiha, Uzumaki and Senju Clan presets, each using its existing exclusive bloodline gene and normal human appearance. Biotech required. Existing random bloodline rarity is preserved.
- Added Qinglan the Mentor, Chijin the Warlord and Fuyun the Unpredictable, with distinct event pacing and native shared/DLC quest systems. Difficulty remains player-selected.
- Added scroll supplies, mentor advice and ninja assaults. These incidents are explicitly scheduled by the new storytellers and have zero random-selection weight for ordinary storytellers. Mentor advice grants one eligible colonist 10 trained chakra capacity and 1000 Chakra Control learning experience.
- Ninja assaults use hostile human factions and train up to six attackers in basic chakra and one matching elemental attack. Base raid points are scaled by 0.75. A saved NPC registry processes up to 12 attackers per 120 ticks; NPC casts use independent jobs. Normal raids are unchanged.
- Added Ninja Squad (three novices), Uchiha Survivor (one Uchiha), An Unproven Jinchuriki (one host and a random unique beast), and A Fallen Clan (two Uzumaki survivors), with distinct limited supplies and scrolls. Starters know Transformation. The two clan-specific scenarios require Biotech.
- The jinchuriki origin waits for landing before sealing an available, unreserved beast. It retains the exact unique world pawn, starts at zero recognition and leaves borrowing and advanced forms locked. Only selected starters receive origin effects. Persisted preparation/completion flags and pawn references prevent replay or refills after loading.
- Three original storyteller portraits generated with the built-in imagegen tool, with RGBA transparency and separate version-folder delivery. Existing textures are unchanged. Prompt provenance is included.
- Four builds: zero warnings/errors. 1058 new runtime/native-shape checks, 3146 existing main checks, 134 Edo checks and 589 package/reference checks passed. No game launch or player-save edit. Full world creation, native pawn arrival/generation, live NPC casting, supply delivery, portrait layout and performance remain unverified. Offline fixtures substitute external skill/resource/ability-construction and host-marker boundaries.

---

### 2.0.107: Golden apparel, cloaked clones, body-shaped gate aura and gentler transfer
- Active human beast-chakra/cloak forms render apparel in gold, including baked red/blue/grey pixels and nested apparel nodes, preserving ink, shading and alpha. The original texture and saved dye remain unchanged. Mode exit restores normal rendering; portraits, cache captures and statues are excluded. Temporary textures share a bounded 96-entry/64MiB cache with 16 transition levels and tint fallback.
- Shadow clones inherit the source's current cloak appearance, gold tint and contour flame through persisted marker data. No extra beast, identity, host registration or usable beast reservoir is created. Legacy clone visuals can migrate from the source's active mode on load.
- Enabled beast borrowing pays normal ninjutsu/ocular costs before personal chakra. Mixed beast/personal/permitted-overdraw affordability and payment now agree. Lightning-mode upkeep/shields and Edo-control upkeep also pay the beast reserve first. Clone energy allocation and the gentle-transfer personal-energy rule remain.
- Eight Gates aura follows the actual dressed silhouette and facing: green through gate 6, blue-white at 7 and red at 8. Steam spawns on exterior alpha edges, rises close to the body and fades, replacing the wide teardrop ring. Interior transparent holes are ignored. Capture is limited to once per rendered frame with 64 cached entries; Night Guy keeps its special dash effect.
- Successful transfers keep original-host weakness but remove new-host shock, the -30 will-shock memory and random mental-break roll. Failure/interruption penalties remain. First loading this version clears legacy transfer shock only for living genuinely sealed hosts; unrelated moods and mental states remain.
- Earth-wall HP is halved again: 1219 becomes 609, or one quarter of the pre-106 value. Versioned migration retains proportional damage and runs once. Width/layer scaling is unchanged.
- Optional compatibility with the installed Krafs.LevelUp suppresses its real learning/aptitude notification callbacks during clone generation and identity copying. Normal learning resumes immediately, including after errors. Level Up files/settings are unchanged.
- Four 1.6/1.7 builds: zero warnings/errors. 3146 main and 134 Edo checks passed, 3280 total including 150 new checks. Native Scribe, resource spending, texture caching, contour sampling and installed Level Up callbacks run; external UI/scheduling and some health/mood output boundaries are substituted. Original texture hashes match. No game launch or save edit. Live visuals, unreadable-texture GPU readback and battle frame rate remain unverified. Host-death behavior is unchanged and has no automatic release/rebirth routine.

---

## Previous release notes

### 2.0.106: Half-durability earth walls and reliable gentle beast-transfer preparation
- Final earth-wall maximum HP is halved, rounded down, with a minimum of one. 2438 becomes 1219. Width and physical layer scaling remain. Ordinary buildings are unaffected.
- Existing walls migrate remaining HP once on load, retaining damage proportion. A saved migration marker prevents repeated halving. New walls start with the reduced maximum.
- Healthy original hosts use ritual-specific bed movement and awake lying toils, without vanilla medical-rest eligibility or a surgery bill. Medical designation, bed suitability, prisoner/slave settings, ideology, burning and occupancy still apply.
- The new host and sealer receive separate stations. All participant jobs reserve before anyone is interrupted, opportunistic hauling is disabled, and actual startup is verified before displaying the gathering notice. Failure cleans ritual reservations and started jobs, retaining the sealed beast and reporting a reason. Uninterruptible jobs, invalid preparation and timeouts report failure.
- The cancel-command tooltip shows participant arrival and channel progress. Operator station and diagnostic data persist; old bed targets migrate without shifting the original two-toil save indices. Channel cost, chance, dangerous interruption and the unique original-beast transaction remain unchanged.
- Four 1.6/1.7 builds have zero warnings/errors. 2996 feature/regression and 134 Edo checks passed: 3130 total, including 80 new checks. All textures retain their hashes. Offline fixtures replace selection/eligibility, native reservation/scheduling and notification boundaries; production preparation transactions, cleanup, driver generation, posture, durability and Scribe run. Live pathfinding and the complete timed ritual remain untested. No game launch or save edit.

---

## Previous release notes

### 2.0.105: Clone casting, thick earth walls, developer controls, exclusive bloodlines
- Manual selected-group area casts validate and queue every eligible member without using the automatic squad throttle. Automatic area turns now advance through the squad instead of alternating between two early-updated clones; cooperative turns include the whole selected team and advance beyond its last member. Automatic effect coordination remains, with bounded anchors and short eligibility caching.
- Earth Wall has 1–5 physical layers at cast levels 1–5. Existing width/durability scaling remains. Depth extends away from the caster with filled oriented cell footprints; occupied and invalid cells are skipped.
- Temporary clones cannot create shadow, multi-shadow, water or wood clones. New clones do not inherit those creation techniques; live ability checks and actual creation paths reject old and orphan clones too. Ordinary jutsu and original-pawn summoning remain available.
- Developer mode → Debug actions → Ninjutsu: thirteen entries provide a numeric panel, all-resource refill, personal chakra/natural energy, stamina, ocular and beast refills, +1000 chakra capacity, +100 to each body attribute, learning all ordinary ninjutsu, mastering known jutsu, maximum beast bond, resetting cooldowns and unlocking all five natures. Direct commands affect eligible selected pawns; the panel edits one chosen pawn.
- The panel edits permanent trained capacity, stored chakra/natural energy, strength/agility/endurance, Chakra Control and Intellectual levels. Invalid numbers are rejected and stored energy is bounded. Body-only edits with zero chakra fields preserve a chakra-less constitution. Explicit chakra grants or learn-all can enable chakra. Edo capacity edits also update its stored original capacity; Edo casting restrictions remain.
- Learn-all covers elemental, sealing and Edo techniques without inventing ocular organs. Mastering known techniques selects up to level 5, respecting the Edo level-3 limit. Existing save fields persist capacity/mastery, and saturated mastery counters cannot overflow. Cooldown reset does not cancel active channels.
- Maximum bond requires the same actually sealed beast and supplies the 45-day, 100-trust, 30-conversation conditions. It does not create a beast or replace its owner. Beast-energy refill is separate and uses the current unlocked capacity; ocular refill uses the actual eye-dependent reserve.
- Uchiha, Uzumaki and Senju are mutually exclusive. The vanilla xenotype editor keeps the already selected bloodline and rejects a second until the first is removed. Native exclusion tags cover generation/inheritance/overrides; legacy mixed data cannot stack chakra or body-health bonuses. Individual bonuses, rarity and value order remain. This supersedes the old mixed-bloodline release note.
- Four builds for 1.6/1.7: zero warnings/errors. 2916 feature/regression checks plus 134 Edo checks passed, 3050 total. All textures are unchanged. Fixtures substitute selection, validation, job/ability construction, readiness and health-notification boundaries; production fan-out, turn cursors, wall geometry, resource/study/mastery mutation and native Scribe run. In-game navigation, combat, frame rate and window rendering remain unverified. No game launch or save edit.

---

## Previous release notes

### 2.0.104: Ninja bloodline genes
- Adds the hereditary Uzumaki, Uchiha and Senju genes under Ninja bloodlines. Requires Biotech for genes; other mod features remain available without it. Use the vanilla custom xenotype or developer gene interfaces; endogenes follow native inheritance.
- Uzumaki: +1000 chakra capacity, recovery ×4 including while active, body-part health ×2.5, natural healing ×4, immunity gain ×2.5, incoming damage ×0.8.
- Senju: +3000 chakra capacity, recovery ×6 including while active, body-part health ×4, natural healing ×12, immunity gain ×4, incoming damage ×0.5. Heals up to six worst injuries by 2 HP per second including scars. Regrows at most one missing part per game day, with an initial one-day delay; preserves prostheses and cannot resurrect the dead.
- Uchiha: awakens single-tomoe Sharingan in natural eyes at biological age 6, or on the first check for an older carrier. Preserves prostheses, missing eyes and existing advanced ocular powers. Uses existing evolution mechanics and persists its one-time awakening state.
- Rarity/value order: Senju, Uzumaki, Uchiha. Selection weights 0.02 / 0.10 / 0.25; native gene-pack market-value factors 6 / 3 / 1.5. Approximately 0.2% / 0.8% / 2% of newly generated non-player baseliners receive one bloodline. No existing pawn reroll, save edit, inherited newborn overwrite or insertion into forced custom gene sets.
- Mixed bloodline capacity adds; recovery takes the strongest factor (×6 maximum here). Health/stat factors stack normally. No periodic chakra refills. Removal revokes bonuses and caps stored energy. Active bloodlines can enable chakra while preserving the original chakra-less flag. Temporary clones follow source chakra capacity/recovery without gaining gene vitality, regeneration or awakening eyes.
- Four builds for 1.6/1.7: zero warnings/errors. 2713 beast/transfer/contour/bloodline checks and 134 Edo regressions passed (2847). Covers native patch binding, gene activation/age, HealthScale, actual chakra ceilings, removal, eye preservation, awakening deduplication, six-injury healing, both tick entry points, initial regrowth delay, Scribe, clone isolation and schemas/assets/rarity.
- Gene fixtures replace eye-add/health notification boundaries and the vanilla base Gene interval optional mental-break check; custom Pulse, wound Heal values, age/activation, native HealthScale and chakra properties run. Existing transfer fixture boundaries remain. The game was not launched. Live gene UI, inherited births, combat healing and body-part regrowth remain unverified in game.

---

## Previous release notes

### 2.0.103: Gentle beast transfer (advanced sealing transfer)
- Original host: Health → Operations → Add bill → Gentle beast transfer. A childbirth-style preparation window assigns the living original host, living empty new host, a different allied sealer who knows Eight Trigrams Seal, and a medical bed. No DLC required; clones are excluded. Colony prisoners may be patients. Downed donors must already be rescued to the selected bed; downed recipients must be in a bed within 3 cells.
- Success = 35% + Intellectual level ×1.3% + Chakra Control level ×1.9%, capped at 99%, fixed when preparation begins and displayed in the window.
- Channel for 18000 ticks (about 5 minutes at 1×). Default cost = 1000 + base beast capacity ×0.4, scaled by the existing global chakra cost setting. Kurama costs 3000. Pay 10% when channeling starts, then installments. Only the sealer's personal chakra is used, with no beast borrowing or bodily overdraft. Existing Edo infinite-chakra rules remain.
- Gathering cancellation is harmless. Once channeling starts, interruption, actual damage, stun, mental states, displacement, reassignment, an unusable bed, losing seal eligibility, seal suppression, insufficient chakra or a failed roll unleash the same enraged beast. If no release cell exists, preserve its identity/seal and retry at a bounded rate.
- Success changes ownership of the same stored world pawn without spawning a copy or requiring Sharingan control. The original host loses access immediately; the new host builds a fresh bond. Energy and the unique ledger are preserved without refilling.
- Original host: five days of debilitation (movement ×0.45, work ×0.35, melee ×0.55). New host: one day of mental shock (work ×0.5), three days of -30 mood, and a 5% immediate berserk chance; ordinary mood mechanics still apply afterward. The transfer inflicts no wounds, organ damage, vital-capacity reduction or execution. Failed/interrupted open rituals also cause aftermath. External combat damage retains its normal consequences.
- Session roles, bed, position, stage, progress, paid chakra and success chance persist. Terminal stages precede job cleanup to avoid duplicate releases or rerolls. Participant beast actions are suppressed during the ritual. A legacy invalid Edo JobDef XML field was removed. Existing art and 2.0.102 contour transformations remain.
- Four 1.6/1.7 builds have zero warnings/errors. 2607 beast/transfer/contour checks plus 134 Edo regressions passed (2741). Native surgery/cancel/damage hooks, schemas, Scribe, payment conservation, interruptions and the production unique-owner transaction are covered. Transaction fixtures substitute only health-marker notification and player-faction lookup boundaries.
- The game was not launched and saves were not edited. The live surgery menu, three-pawn navigation/reservations, channeling, combat interruption and map-state load recovery remain unverified in game.

---

## Previous release notes

### 2.0.102: Reference-based transformations and silhouette-attached flames
- Reference: BV1FD421s758, 26:04–26:23 and 27:24–27:29. Human chakra/cloak activation takes 6 continuous seconds: close gold flames rise, the body brightens, a white-gold curtain hides the switch, then fades. Full manifestation/return takes 5 seconds. Cinematic cuts/reaction shots are omitted. The form still changes at 60% under opaque cover.
- Actual silhouette extraction: the native pawn cache renderer captures a 128×128 transparent image including apparel, hair, headgear and facing. Exterior flood fill excludes enclosed transparent holes. Gold outlines and curling upward flames originate at its outer edges. Full forms use their actual beast texture alpha; golden Kurama uses directional sheet panels and mirrored west UVs.
- Human modes gain progressive white-gold material tint without changing texture assets. Active human hosts use native direct drawing at distant zoom to avoid baking temporary glow into the shared atlas or portraits. Stopping restores normal appearance.
- The old long radial rays are replaced by a continuous white-gold veil, gold middle layer, soft orange edges, curved rising flames and a few lifted dark fragments during large eruptions. Effects follow the pawn without a full-screen flash.
- Appearance changes invalidate cached contours. Readbacks are limited to one per rendered frame and one refresh per second per existing view. At most 24 pawn/view/form entries, 16 motion frames each, 80 flame tongues and 4096 contour edges per entry; at most 192 shared transition meshes. No swarms of particle Things. Weak references avoid retaining old games; evictions destroy meshes. Capture failure safely falls back to the prior cached aura with rate-limited retries.
- All texture bytes, including the corrected 2.0.101 golden Kurama art, remain unchanged. Existing movement factors, support unlocks, faster manifested charging and one-third volley damage/blast radius are preserved.
- Four 1.6/1.7 builds: zero warnings/errors. 909 beast/contour/transformation checks plus 134 Edo regressions passed, 1043 total, including real directional alpha masks, holes, concave outlines, winding/bounds, native Harmony hooks, Scribe and covered swap timing.
- Production geometry was inspected over the actual golden sprite offline. The game was not launched and saves were not edited. GPU capture/readback, live blending, apparel changes, occlusion and frame rate remain unverified in game.

---

## Previous release notes

### 2.0.101: Beast cloak, gradual transformations and golden Kurama fixes
- Beast Mode is now the cloak, with no separate toggle. It uses cloak factors: melee/taijutsu x3.3, offensive ninjutsu x2.5, incoming damage x0.4, drain 12 beast chakra/second. Full manifestation retains its bonuses and 30/second drain.
- Chakra/cloak activation takes 3 seconds, rising gold flames and white-gold light hide the body before the switch. Full manifestation and return take 4 seconds; the body changes at 60% while fully covered. Transition state persists. Incapacitation, mental states, suppression, death, exhaustion or explicit stop cancel it.
- Cached procedural meshes provide rising flame ribbons, expanding rays and an opaque core, with at most 64 transition mesh frames, following the pawn without a screen-wide flash or large numbers of independent particles.
- Mode movement factors: Chakra x3, cloak x6, full manifestation x1, returning to human cloak restores x6. These multiply existing normal stats and innate host passives.
- Kurama chakra support unlocks at early recognition, checked in both UI and action. It is unavailable during transformations. Recognition continues to permanently disable rage.
- Full manifestation charges the first Beast Ball six times faster: Kurama 12 to 2 seconds; Gyuki 10 to about 1.67 seconds. Follow-up charges take about 0.33 seconds, versus 1 second normally.
- Every three-shot volley projectile, including the final shot after reload, has one third of single-shot damage and blast radius. Dedicated Gyuki/Kurama volley definitions preserve shared single-shot definitions. Kurama single: 10000 damage, radius 28.8; volley: 3333 integer-rounded damage per shot, radius 9.6. Costs, 120-cell range, original single-shot safety distance and launch sound remain.
- Golden Kurama directional art revised with tail roots at the rear pelvis. The rear-view tail fan overlaps the rump and upper hind legs in the foreground. Rear head and ears have no front-facing inner-ear cavities, eyes or cheek stripes. Paws use compact animal proportions and rear-facing hocks. The transparent 3:1 sheet is sampled directly without cropping or recoloring. Wild Kurama and all other beasts retain their textures. Built-in image_gen prompts are included.
- Four 1.6/1.7 builds have zero warnings/errors. 644 beast/transformation checks and 134 Edo regressions passed, 778 total, including covered swap timing, native Scribe, legacy cloak migration, support gates, charging, final volley projectile and 64 geometry frames. Production meshes were rendered offline for inspection.
- The game was not launched and player saves were not edited. Live material blending, occlusion, movement and Beast Ball combat remain unverified in game.

---

## Previous release notes

### 2.0.100: Disable rage after beast recognition
- Before recognition, drawing beast chakra still builds rage and can trigger rampage.
- Unlocking early Chakra Mode permanently disables rage, including while modes are off, borrowing directly, switching cloak or entering advanced Beast Mode.
- Recognition clears old rage and beast-induced berserk, removes its status and cancels random rampage shots. Unrelated mental states and normal manual Beast Ball volleys are preserved.
- The combined resource panel hides recognized hosts' rage rows and the tooltip omits their rage values. Unrecognized hosts retain rage; mixed selections only count hosts still subject to rage.
- Early chakra still requires complete exhaustion before regeneration starts. Advanced mode keeps regeneration during use.
- Four 1.6/1.7 builds have zero warnings/errors. 506 beast checks and 134 Edo regression checks passed, 640 total, including native Scribe, legacy rage cleanup, manual volleys and actual combined-panel row construction. The game was not launched; live map combat and rendered UI appearance remain untested.

---

## Previous release notes

### 2.0.99: Beast trust, chakra modes and full manifestation
- Build a relationship with the sealed beast. Recognition requires 15 sealed days, 10 completed talks and 35 trust. Full bonding requires 45 days, 30 talks and 90 trust. Each talk takes 2500 ticks (about one game hour) and has a one-day cooldown after completion; interruptions do not grant trust. Waiting alone is insufficient. A different host starts a new relationship; resealing into the same host preserves it.
- All controls stay in the existing Tailed beast abilities menu and use the combined resource panel with the current capacity. Existing automatic combat defaults remain unchanged.
- Early Chakra Mode: a pool of 30% base capacity, capped at 1200. Drain is 10/second. No regeneration while any remains, including with the mode off. Exhaustion forces deactivation and locks borrowing until a one-game-day recharge completes. This also applies when selecting early mode after full bonding. Melee/taijutsu ×1.65, offensive ninjutsu ×1.4 and movement ×1.25; Kurama senses hostile intent.
- Advanced Beast Mode: twice base capacity and triple regeneration, including during use; drain 6/second. Kurama has 10000 capacity and recovers 75/second. Melee/taijutsu ×2.3, offensive ninjutsu ×1.8 and movement ×1.5. Voluntary Beast Balls require this mode and bonding; Kurama single shots and three-shot volleys remain. Existing uncontrolled rampage attacks remain; mode use greatly reduces rage gain.
- Toggleable cloak: drain 12/second, melee/taijutsu ×3.3, ninjutsu ×2.5, movement ×2 and incoming damage ×0.4. Full manifestation: drain 30/second, melee/taijutsu ×5, ninjutsu ×3, movement ×2.2 and incoming damage ×0.15, with melee area shock damage.
- The current controlled pawn manifests the beast appearance and keeps movement, drafting, selection, melee orders, skills and equipment. No second unique beast or global race mutation is created; the original remains sealed. Leaving manifestation restores the normal human draw.
- Kurama uses a new golden body, orange edge and dark chakra markings with three directional views. The other eight retain their original textures. Cached meshes sample the sprite sheet directly with no wobble; cached small particles surround the cloak. Existing wild beast textures are unchanged.
- Relationship, talk cooldown, modes, cloak, manifestation and recharge latch persist through Scribe. Unsealing revokes them; suppression, mental states, incapacitation or leaving the map ends the mode. Death stops modes and relationship time. Old saves start with no relationship progress.
- Four builds for 1.6/1.7 have zero warnings/errors. 389 beast checks plus 134 Edo regression checks passed, 523 total, including all nine early recharge cycles, actual taijutsu factors, Scribe, real Harmony application, unsealing, directional UVs, particle geometry and native XML schemas.
- The game was not launched and player saves were not edited. Full map communication, live rendering, movement/melee and Beast Ball combat remain untested in game.

---

## Previous release notes (latest rules above take precedence)

### 2.0.98: Reanimated bodies, release and compact skill menus
- Reanimated people keep every existing need full and skip need interval effects, including food, rest, recreation, mood and comfort. Worn apparel stays at maximum durability; ordinary wear returns when dropped or after liberation.
- Ordinary ninjutsu is capped at cast level 3, including previously saved higher selections. Damage is multiplied once by 0.6. Ocular techniques and taijutsu retain their usual levels, damage and unlock requirements.
- Add Edo Tensei Release, automatically available to reanimations and people who know Edo Tensei under Sealing arts. Target another reanimation to release its soul through native death, leaving its corpse and equipment. Cast on yourself as a reanimation to break control and return to ordinary life, losing immortality, unlimited chakra, frozen needs and apparel durability protection; normal ninjutsu levels and damage return.
- Recall controlled reanimations within 30 cells by name from the Edo Tensei menu. The original body and equipment enter the saved archive and can be summoned through a coffin again. Control/upkeep tracking is removed only after successful storage. Uncontrolled bodies cannot be recalled to bypass control requirements.
- Collapse basic/support, space-time, taijutsu, sealing and tailed beast skills into menus. Edo and its release share the existing seals folder. Existing elemental/ocular folders and shared clone abilities are preserved; beast borrowing toggle and disabled skill states remain visible in the menu.
- Inherit permanent eyes and their independent progress while retaining ocular organ/unlock requirements. Native-eye provenance follows the persistent reanimated body and transplanted eyes retain their original donor. Edo preparation and release are manual commands.
- Four builds for 1.6/1.7 have zero warnings/errors. 134 offline checks passed, covering native needs/durability, actual Harmony application, saved cast-level restrictions, damage restoration, storage ownership/transfer, menu grouping/toggles, localization and legacy rituals.
- No game launch or player-save edits. Checks use the 1.7 game assemblies and offline fixtures; complete death/liberation, map recall/redeployment and live UI flows remain untested in game.

---

## Previous release notes (latest rules above take precedence)

# Reborn in RimWorld: Rise of the Strongest Shinobi

Version **2.0.94** for **RimWorld 1.6 and 1.7**. Author: **吴织亚切**.

## Installation and language

Requires **Harmony** and the **Royalty DLC**. Enable this combined mod and disable the old standalone Sharingan and Ninjutsu mods to avoid duplicate definitions and assemblies.

Choose **English** in RimWorld's language settings. Technique names, items, scrolls, buildings, conditions, recipes, research, training menus, Ninja Information, messages and mod settings will use English. Simplified Chinese remains available in the same installation. No separate English mod is required.

Back up saves before updating. Existing package IDs, Def names, saved fields, learned techniques, affinity and mastery records are preserved.

## Chakra and learning

Build a **chakra training spot**. Idle colonists train automatically; select a pawn and right-click the spot to choose capacity/control or an unlearned nature. Two game hours of daily training add up to five capacity, with no gameplay capacity cap. Rest, meals and soldier pills replenish chakra; training itself does not.

New pawns have a 30% chance of no chakra, 61% one nature, 5% two, 3% three and 1% five. Multiple innate natures receive one randomly chosen primary affinity. Innate affinities are fixed; other natures can be acquired later. Pawns without chakra can follow taijutsu and the Eight Gates.

Read a technique scroll to learn it. Learning requirements are **Chakra Control / Intellectual**: D 0/0, C 4/2, B 8/4, A 12/7, S 16/10. Elemental techniques require the corresponding nature. No psylink level is needed. Flying Raijin requires its S-rank scroll and unlocks marking and teleportation together.

Mastery stages are **Novice, Beginner, Practiced, Proficient and Mastered** at 0/25/50/75/100%. Elemental attacks grow in damage, reach and area with mastery, maximum chakra and control. A Great Fireball at around 100 capacity/Novice reaches about 10 cells and leaves a five-cell-diameter fire area; at 1000/Mastered it reaches about 55 cells with a 20-cell-diameter fire area.

Clone and Transformation mastery improves seal speed. Body Flicker improves distance; Mystical Palm treats up to 1/2/3/4/5 non-permanent wounds. Ordinary Sharingan genjutsu and Hypnosis Eye gain duration; Sage Mode gathers natural energy faster. Special ocular techniques and Rinnegan abilities keep their existing rules; Susanoo has its own growth path.

## Elements and clones

Elemental cycle: **Fire > Wind > Lightning > Earth > Water > Fire**. Water extinguishes fires, wind strengthens them, and lightning conducts through water and metal flooring. Technique collisions compare casting strength; a sufficiently strong technique can overcome a weaker one despite an elemental disadvantage.

Choose shadow clone count when casting. The original retains at least 50 chakra. Ordinary clones require 30 remaining chakra each, up to five; Multi Shadow Clone requires 20 each, up to fifteen. Clones spawn in sequence and share energy. Shadow clones copy related skills, appearance, techniques and mastery, excluding implants.

Drafted originals create drafted clones. Autonomous clones disperse, favor affinity and low cost, use area attacks against groups and reposition between casts. Their techniques protect the original and allies. Select multiple pawns to order a shared technique. Clone portraits can be collapsed. Click either clone technique again to dismiss them. Depleted or destroyed clones disperse without normal colonist death notifications or death memories.

## Eight Gates and eyes


Sharingan evolves through tomoe stages, Mangekyo, Eternal Mangekyo and Rinnegan. Ocular techniques come from eye implants and awakening, not scrolls. Mangekyo techniques include Kotoamatsukami, Tsukuyomi, Kamui, Amaterasu and Izanagi. Overuse can cause blindness. A relative's same-side Mangekyo enables Eternal fusion and Susanoo; its forms grow over time. Hashirama cells and the relevant research allow Rinnegan awakening.

Rinnegan abilities include Shinra Tensei, Super Shinra Tensei, Bansho Ten'in, Chibaku Tensei, Tengai Shinsei and Rinne Rebirth. Amenotejikara requires the appropriate inherited eye origin.

## Verification boundary

Both assemblies compile without warnings or errors. English/Chinese key parity, format arguments, definition paths, XML, package CRC and installed hashes are checked. In-game English layout and gameplay have not been visually tested for this update.

[Taijutsu and stamina]
Humanlike pawns have an independent stamina bar. Train strength, agility or endurance at the taijutsu training spot, using the shared 10-point daily budget. Right-click to choose a pawn’s automatic focus. After at least one training point, Leaf Whirlwind, Dynamic Entry, Shadow of the Dancing Leaf and Lion’s Barrage unlock at Melee 3/5/10/12. Active physical techniques spend stamina; normal melee attacks do not. Rest speeds recovery.

Complete the Eight Gates scroll first. After learning, opening gates depends on current stamina: 40/80/140/220/320/440/1000/1300. Opening spends 25% of the requirement, followed by continuous upkeep. No Melee threshold, accumulated cast count, per-session use limit or two-day recovery is required after learning. Ultimates still require their respective active gates. The Gate of Death remains irreversible and fatal.


## 2.0.34 Information and Settings
- Four information tabs: Overview, Chakra Natures, Taijutsu & Gates, and searchable Techniques. Detailed rules appear on hover.
- One settings entry: Naruto: Ninjutsu & Ocular Arts. Existing ocular and ninjutsu settings are preserved.
- New controls: stamina capacity, recovery, training gains, Gate upkeep, and the caster's chakra reserve (minimum 50). Defaults preserve previous balance.
- Reset applies only to the current category. Gate thresholds and the fatal Eighth Gate remain unchanged.

## 2.0.35 Taijutsu balance and melee followups
- Base damage of Leaf Whirlwind, Dynamic Entry, Dancing Leaf and Lions Barrage reduced by 25%, including the barrage opening strikes.
- Slightly lower damage scaling from stamina capacity; strength training still improves damage.
- Automatic combat follows each successful taijutsu technique with two regular melee attacks before choosing another technique. Nearby enemies can still be attacked normally when techniques are unavailable.
- The four basic taijutsu techniques have no hand-seal warmup. Native melee motion, spinning air trails, dash trails and per-hit impact effects improve feedback. Daily training remains capped at 5 points and resets the next day.

## 2.0.36 Endurance growth and eye visuals
- Each endurance point adds 1 maximum stamina. Default daily endurance training adds up to 5 maximum stamina; existing endurance uses the updated conversion.
- The Eyes settings tab restores Show eye visuals, preserves the legacy drawHumanEyeOverlays preference and refreshes pawn visuals immediately when toggled.


## 2.0.59 Fire, water and elemental interactions
- Great Fire Annihilation returns to its original moving fire wave and native flame particles. The wave expands linearly and fades behind its moving front; current progression and elemental interactions remain.
- Great Breakthrough uses matching particles throughout its attack and fading tail, avoiding an emitter-change gap. The tail adds no damage.
- Great Waterfall no longer creates the final circular spray. Its crest keeps moving forward and fades over about 0.75 seconds after arrival; damage rules remain.
- Steam-induced rain lasts about three game hours, then restores the preceding dry weather, unless a forced weather condition takes precedence. Natural rain is unaffected.
- Slashing Dance has been removed from learning and combat. Loaded abilities are removed; old scrolls remain readable by saves but no longer teach the art or appear in normal stock/rewards.
- Lightning Pulse conducts from empty water or metallic-floor landing cells, using the existing rapid, gradual conduction system.
- Both Release builds passed without warnings or errors. Gameplay and visual changes have not yet been verified in game. Installation is pending while the game is running.


### Eight Gates technique icons
Technique icons now follow the currently active gate. Gates 0-5 hide all four ultimates; Gate 6 shows Asakujaku; Gate 7 adds Hirudora; Gate 8 adds Sekizo and Night Guy. Lowering or closing the gates hides unavailable icons without removing mastery or cooldown. Opening a gate grants its techniques immediately. Existing stamina, gate and cooldown checks remain. No new nested menu was added.


### Rasengan impact feedback
A damaging Rasengan hit creates a light expanding shockwave, knocks a surviving target back about one cell and stuns it for 45 ticks (about 0.75 seconds at normal speed). Knockback respects obstacles, occupied cells and restraints. Clone ally protection remains. The shockwave adds no area damage; original damage, progression and costs are unchanged. Not yet tested in game.


### 2.0.59 — Susanoo attacks and Rasengan
- Active Susanoo stages 1/2/3 grant +70%/+270%/+810% ordinary attack damage (1.7x/3.7x/9.1x), covering melee and ordinary weapon projectiles. The old flat melee follow-up damage is removed.
- After hand seals, a rotating Rasengan orb follows the caster and disappears on the next successful melee hit. Misses preserve it.
- Mastering Rasengan (100%) automatically unlocks Odama Rasengan, including eligible old saves. It shares Rasengan mastery and has twice its base impact damage, with a base chakra cost of 70. The two ready effects are mutually exclusive.
- Both abilities have new transparent blue orb icons. Odama uses a larger icon sphere and a larger in-world orb. Clone melee enhancement logic recognizes it.
- Release builds passed with zero warnings/errors; XML, translations, stage factors and transparent texture references checked. Gameplay has not been verified. Prepared package only: installation awaits the user's game exit.


### 2.0.59 — Chakra training branches and lightning charging
- Hand-seal control, ninjutsu control and nature mastery join strength, agility and endurance in the shared 10-point daily plan. Ordered and idle training spend the assigned branch budget. Old four-branch plans expand without losing existing allocations or spent points.
- Seals improve warmup, cooldown and damage interruption resistance. At 2000 points, mastered C-rank or lower techniques with a base warmup of at most one second become instant. At 3000 points, mastered A/S-rank techniques resist ordinary damage interruptions; downing, stuns, restraints and forced interruptions still apply.
- Ninjutsu control is the renamed capacity branch: one point adds one trained maximum chakra, with reduced costs, weaker overdraw exhaustion and faster exhaustion recovery after chakra rises above 10%.
- Nature mastery boosts primary elemental damage, range, pressure, penetration and favorable counters, reduces enemy primary-affinity resistance, and extends burn, wet, water-wall and water-vortex effects. Other known natures receive 40% of the bonus. Bonuses use points/(points+1000) diminishing returns.
- Lightning Pulse, Earth Discharge, Chidori and Lightning Cutter can charge native batteries and storage using CompPowerBattery. Each cast delivers at most 600 Wd across all batteries, accounting for native charging efficiency. Direct and conducted hits share the budget and cannot repeatedly charge the same battery. These hits do not damage or EMP-disable storage. Full, broken and EMP-disabled batteries obey native acceptance limits. Thunderfall, large discharges and persistent enchantments are excluded.
- Both clone types inherit independent attributes and saved training ledgers. UI, facilities and ability descriptions are localized in English and Simplified Chinese.
- Release builds: zero warnings/errors. XML/translation checks and actual ledger migration/budget regressions passed. Isolated in-game training and battery fixtures were added but were not run during this turn. Gameplay and visuals remain unverified. Installed version 2.0.59 in the Steam mod directory on 2026-10-07 after the game exited; all delivered file hashes match. In-game UI and charging behavior still await testing.


### Rasengan texture loading fix (2.0.60)
- Moved both Rasengan orb textures into the enabled 1.6/Textures directory, fixing missing textures in ability icons and following spheres.
- Installed files and texture references verified. Assemblies and combat rules are unchanged. Restart the game to reload cached textures; in-game display still awaits verification.


### Automatic combat strategies and melee-pressure fix (2.0.61)
- Ninja Information now has a Combat Tactics page with separate original-pawn and clone strategies: Balanced, Melee Pressure, Ranged Pressure, Skirmish and Kite. Ability priorities are independently configurable for the original and both clone types.
- Melee pressure approaches enemies, uses nearby enhancements or taijutsu, and follows up with ordinary melee. Ranged priorities and squad volleys cannot override it. The Melee Pressure formation enforces this style and positions melee clones near their assigned enemy.
- Balanced adapts to distance. Ranged Pressure maintains safe firing distance; Skirmish repositions sideways between attacks after two attack actions; Kite retreats first when enemies approach. Movement waits for casting and weapon warmups to finish.
- One decision controller handles the original, shadow clones and wood clones. Automatic casts leave a 180-tick gap for ordinary attacks; active enhancements and taijutsu followups take priority over another cast.
- Preferred ranged distance is adjustable from 8 to 28 cells and clamped to available jutsu or weapon range. Close enemies use melee self-defense when escape is blocked. Existing formations, target assignments, combinations, friendly protection and global casting switches remain effective.
- Manual orders take priority. Strategy changes cancel affected automatic jobs and pending squad followups. Existing saves default to Balanced while retaining clone formations and priorities.
- Fixed a pre-existing duplicate NCT_Help translation key. Both Release builds passed with zero warnings/errors. Thirteen actual policy regressions and fifteen isolated in-game decision checks passed, including real shadow and wood clones. Installed file hashes match; package updated. The disposable test process is closed and player saves were untouched. Layout and sustained large-battle behavior have not been visually checked.


### Live ability priority inventory (2.0.62)
- Replaced the attack whitelist in the priority UI with a fresh inventory of abilities currently learned by the original and its shadow/wood clones. Newly learned techniques, large Rasengan unlocks, gate techniques and evolved ocular abilities appear immediately; lost abilities leave the list.
- Groups cover taijutsu/gates, melee enhancements/Rasengan, ninjutsu/support and ocular/bloodline abilities. Clone-only powers are included, with unavailable original-pawn entries marked Not learned. Original abilities can configure future clones.
- Original and clone priorities remain independently saved by ability ID and are preserved across inventory refreshes. Retired Slashing Dance and foreign mod abilities are excluded.
- Conditional/manual abilities retain their original requirements and targeting behavior. Inventory membership does not bypass tactics, range, gate or target restrictions.
- Both Release builds passed with zero warnings/errors. Twenty-two offline inventory regression cases passed, alongside coverage of 86 active mod ability definitions and unique bilingual translation keys. Installed files and package hashes verified. The game was not launched, as requested; this UI change has not been tested in-game.


### Movement ability priority fix (2.0.63)
- Movement decisions now honor Flying Raijin and Body Flicker priorities during melee pursuit, kiting, repositioning, formation moves and guard returns, for the original pawn, shadow clones and wood clones.
- Priority is compared before movement type. At equal priority, use an existing shared mark first, direct Body Flicker second, and prepare a new mark followed by Flying Raijin last. Automatic preparation requires both mark and teleport to be enabled and usable; it follows the higher linked priority.
- Normal priority reserves teleport for tactical moves. Preferred and highest priority also allow useful pursuit, retreat and repositioning, with attempt intervals of about 10, 4 and 2 seconds at normal speed. Teleports must cover at least 6 cells and improve distance to the intended position by at least 3 cells; local adjustments remain ordinary walks.
- Ordinary walking no longer resets the teleport interval. Shared marks, learning requirements, chakra costs, automatic casting switches, safe landings and manual orders remain enforced. After preparation, teleport only when an actual mark exists; otherwise walk.
- Both Release builds passed with zero warnings and errors. All 22 offline movement policy checks and XML/localization checks passed. The game was not launched, as requested; in-game behavior remains unverified.
- Installation: installed to the Steam mod directory on 2026-10-07 after the user saved and exited. SHA256 hashes match for all 395 delivery files, and the package is synchronized. The game was not launched; in-game behavior awaits user testing.


### Physical training hover descriptions (2.0.64)
- Strength, Agility and Endurance in the daily training plan now have hover descriptions over their names and allocation values. Each shows its growth effects, current bonuses and the shared rule of 1 base maximum stamina per point actually trained.
- All three descriptions list the four basic taijutsu skills, their actual localized names, required Melee levels and current unlock status. Existing requirements remain: at least 1 total physical training point and Melee levels 3, 5, 10 or 12. No separate attribute requirement is added. Eight Gates still depend on current stamina.
- Chinese and English text are synchronized. The NinjutsuSystem Release build passed with zero warnings and errors; XML parsing and uniqueness checks for all 7 added keys in both languages passed. Combat values and training rules are unchanged. The game was not launched; tooltip layout has not been verified in-game.
- Installation: synchronized to the Steam mod directory and package on 2026-10-07. All 395 delivery files have matching SHA256 hashes. The game was not launched.


### Sharingan kill attribution and travel training protection (2.0.65)
- Eye tooltips explain the active evolution rules. Kill evolution remains disabled by default: single tomoe progresses through being downed or witnessing a close companion being downed; double tomoe can gain progress from kills; triple tomoe uses the death of a close relation; Mangekyo uses blood-relative eye fusion. Enabling kill evolution allows all four eligible tiers to progress through kills. Defaults and thresholds are unchanged.
- Shadow and wood clone kills now credit the original pawn. Direct attacks, projectiles, jutsu and identifiable fire owners use the explicit attacker at death.
- Wound attribution is saved. Lethal injury or blood-loss deaths without a current DamageInfo can use surviving wound records. Blood-loss credit goes to the main contributor among currently bleeding wounds; unknown sources are not assigned to an old attacker. Healed wounds and unrelated disease or starvation deaths do not grant this fallback credit.
- Only new deaths count; repeated or nested Kill calls do not duplicate progress. Successful passive Izanagi resurrection grants no kill progress. Each event still advances one eligible eye, lower tiers first and then lower progress within a tier; tooltips explain this.
- A separate pawn-bound backup protects physical attributes and the daily plan during map/world transfers and saving. If the physical health record disappears or is recreated empty, restore Strength, Agility, Endurance, current stamina, all six allocations, daily usage, training date and fractional growth. Existing live records are not overwritten by stale backups.
- Physical training records are excluded from healing-item and body-part-restoration removal. World ticks tolerate absent movement components. A new day resets daily usage while preserving the plan. Data already lost before a backup existed cannot be reconstructed; use a save from before departure.
- Both Release builds passed with zero warnings and errors. All 43 checks against compiled assemblies passed, including real clone marker ownership, wound attribution and bleeding contribution, plus three isolated native Scribe field save/load checks. All 149 XML files and six added keys in both languages passed validation. Offline serialization bypassed runtime profiling; full game saves and actual caravan return were not tested. The game was not launched.
- Installation: synchronized to the Steam mod directory and package on 2026-10-08. SHA256 hashes match for all 398 delivery files. The game was not launched.


### Direct clone combat style selection (2.0.66)
- All five clone combat styles can now be selected directly. Selecting a non-melee style while using the melee-pressure formation automatically switches the formation to spread attack, so the chosen style takes effect.
- Selecting melee-pressure formation still enforces melee combat. Other compatible formations and all range, spacing, team, combination and ability-priority settings are retained. Original-pawn strategy stays independent; existing manual-order protection and automated-decision refresh are preserved.
- Chinese and English help updated. Both Release builds completed with zero warnings/errors; 23 offline checks against the compiled assembly passed. XML and translation keys validated.
- Deployment: installed together with 2.0.67 on 2026-10-08 and included in the synchronized package. The game was not launched; live UI clicking has not been tested for this change.


### Flying Raijin: Second Step combo (2.0.67)
- Automatically unlocked after learning Flying Raijin and Rasengan, for the original pawn and both shadow and wood clones. Uses the existing shared mark network. Requires being drafted and capable of melee combat; supports manual enemy targeting and automatic combat.
- Prepare an escape mark, mark the enemy's body, form a normal or Giant Rasengan using its existing charge time, teleport to a safe adjacent cell, make one normal melee strike and immediately teleport back. Body marks follow moving enemies.
- Manual use prefers an available, affordable Giant Rasengan. Automatic use compares sphere priorities, preferring Giant on a tie. Reuses existing sphere activation, costs, cooldowns, mastery growth and impact effects; no extra combo damage multiplier or guaranteed hit.
- Checks the sphere cost plus both teleports in advance. Teleportation costs 30 base chakra in total; normal/Giant base totals are 65/100, modified by existing settings and sphere growth. Both teleport costs are paid together before entry, with a safe marked exit verified first.
- New marks obey marking range and validation; existing shared body marks allow a distant ambush within blink range. Automatic use is limited to balanced/melee strategies, joins the live priority catalogue and respects combo/linked ability disable settings and original/shadow/wood automatic jutsu switches. Higher-priority ready attacks remain eligible first.
- A dedicated charge job prevents ordinary weapon auto-fire. New manual orders, changed tactics, undrafting, interrupted charge, lost abilities or invalid targets cancel the sequence. Charge state and return position use native Scribe fields; clone exhaustion recognizes an active combo.
- Both Release builds passed with zero warnings/errors. 37 offline compiled-assembly policy, mark-ownership and atomic sequence checks passed; the 23 strategy-selection regressions also passed. XML and translations validated.
- Verification boundary: native Scribe roundtrip could not be completed in the standalone .NET host because of Unity/runtime differences. Full save/load, live combat sequence and animation have not been tested. No game was launched.
- Deployment: on 2026-10-08, verified the game had closed, synchronized the Steam mod and package (including the 2.0.66 selection fix), and verified all 406 delivered files by SHA256. No game was launched.


### Water Clone and preferred-distance slider (2.0.68)
- Original and clone preferred-distance sliders can now be dragged and saved in every combat style. The setting controls ranged, skirmish and kite spacing; melee still approaches contact. Hover help clarifies this behavior.
- Added C-rank Water Release: Water Clone and its learning scroll, including trader stock, learning/mastery, live priorities, Ninja Information and Chinese/English text. The original must stand in shallow or deep water. Choose 1-5 clones; each 15 chakra above the original reserve (at least 50, configurable) supports one, half the ordinary Shadow Clone threshold.
- Shadow Clone has no separate fixed summoning fee: its debit is the energy assigned to clones. Water Clone transfers half the chakra and natural energy for the same clone count, reducing the actual debit by half and leaving the remainder with the original. Example: from 200 chakra, one shadow clone receives 100, while one water clone receives 50, leaving 150 with the original. Manual dismissal refunds unused energy; damage or loss of water returns none. Unspawned reserved energy is refunded.
- Inherits appearance, copied equipment, learned techniques, taijutsu, progress and tactics. Shares Flying Raijin marks and Second Step ownership. Water-only pathfinding supports deep water, prevents crossing land and blocks dry diagonal corners. Body Flicker and Flying Raijin require free water landing cells; a final position guard also prevents land relocation. Draining or replacing its water disperses the clone.
- Water-blue body/apparel tint uses per-pawn property blocks, leaving shared materials and the original untouched. Uses water splash disappearance feedback. Shares the shadow/water portrait group and shadow automatic ninjutsu/taijutsu switches. Friendly-jutsu protections apply. Shadow and water summon buttons dismiss their own clone types separately.
- Both Release builds passed with zero warnings/errors. 60 offline water-clone checks passed, including allocation, reserve, count, shoreline routing, corners, real ownership/shared marks, friendly protection and nine native interface bindings. The existing 23 combat-style and 37 Second Step regressions also passed.
- Verification boundary: live mouse dragging, tint, continuous summoning/movement and full save/load remain untested. No game was launched.
- Deployment: game confirmed closed on 2026-10-08, Steam mod and package synchronized with per-file SHA256 verification. Previous package and replaced installed files backed up.


### Automatic combat disabled by default and Eight Gates clarification (2.0.69)
- Automatic ninjutsu and taijutsu now default to off for originals, shadow clones and wood clones. Water clones share the shadow-clone switches. The first settings load after this update also disables all six legacy switches once. Subsequent explicit opt-ins are saved normally.
- Disabled mode stops this mod's automatic pursuit, kiting, skirmish movement, clone attack formations, team volleys and automatic Flying Raijin: Second Step. Newly summoned clones do not scatter to attack positions. Tagged leftover automatic jobs are cleared on save loading. Manual movement, attacks, techniques and manual Second Step remain available.
- Enable the desired original/clone switches in Mod Settings > Growth, then draft the pawn. Ninja Information now displays the enabled/disabled state and where to enable it. Tactics, preferred distance and technique priorities can still be configured in advance.
- The starting Eight Gates icon follows the existing stamina-only gate availability rule, which removed learning requirements. It opens a manual gate selector; it does not automatically activate a gate. Chinese and English descriptions clarify this, and the selector is explicitly excluded from automatic casting.
- Both Release builds passed with zero warnings/errors. 42 compiled-assembly offline checks and 37 Second Step regression checks passed, covering defaults, one-time migration, preserved opt-ins, independent actor switches, automatic job tags and protection of manual combo sequences.
- Verification boundary: no game was launched. Full legacy-save loading, actual defensive positions, manual combat and UI behavior have not been tested in-game.


### Restore the Eight Gates learning requirement (2.0.70)
- Corrected the 2.0.69 starting-icon explanation: study the Eight Gates scroll to completion before obtaining and using the gate selector. Stamina initialization no longer grants Eight Gates, and ordinary taijutsu practice does not grant it.
- One-time legacy learning reconciliation preserves completed scroll progress and removes the selector and high-gate techniques accidentally granted before completing study. Chakra-less characters retain support through their existing taijutsu scroll study record. Subsequent learning, clone inheritance and deliberate grants are not repeatedly cleared.
- After learning, the current-stamina thresholds remain 40/80/140/220/320/440/1000/1300. Opening/upkeep costs are unchanged; old Melee thresholds, accumulated-use requirements, per-session limits and two-day recovery do not return. High-gate techniques still require their active gates.
- Gate opening and gate techniques check learning. Ninja Information displays "Eight Gates not learned" instead of available gates for untrained characters. Chinese/English technique descriptions, mod description, tooltips and README were corrected.
- Both Release builds passed with zero warnings/errors. 42 Eight Gates offline checks and 42 automatic-combat-default regressions passed. Tests cover legacy cleanup, completed/incomplete study including chakra-less study, all gate stamina boundaries, unlearned rejection and clone inheritance.
- Verification boundary: the independent .NET host disabled Unity logging/profiling and used fixture Defs/pawns. No game was launched; full save loading, live scroll reading and icon layout have not been tested in-game.


### Rinnegan projectile patch overload conflict fix (2.0.71)
- Fixed the AmbiguousMatchException during SharinganBootstrap initialization. The impact guard previously searched for Impact by name alone; overloads in projectile subclasses could interrupt Harmony registration for the Sharingan assembly.
- The guard now enumerates directly declared instance methods and selects only concrete, non-generic void Impact(Thing, bool) methods. Unrelated overloads, static helpers and inherited methods without overrides are excluded. Native and mod projectile protection behavior is retained.
- Ocular chakra reflection now uses the exact AvailableFocus(Pawn) and SpendFocus(Pawn, float) parameter signatures.
- SharinganCybernetics Release build passed with zero warnings/errors, including its NinjutsuSystem project dependency. 32 compiled-assembly offline checks passed: reproduction of the original ambiguity, overload/generic/abstract/static/inheritance fixtures, 19 loadable native/mod projectile targets and both chakra bindings.
- Verification boundary: the independent .NET host could not load some game types with default interface implementations, so checks used the remaining loadable types. No game was launched and full Harmony startup with the actual mod combination remains untested. Assemblies/package were synchronized with per-file SHA256 checks.


### Tsukuyomi no-effect fix (2.0.72)
- Fixed Tsukuyomi silently returning when a medium/high-sensitivity target could not enter the requested mental state. Mental states are now forced, can wake the target, and are marked as psycast-induced. If the state still cannot start, the existing 15-second mental sluggishness is applied with feedback.
- Existing tiers remain: below 0.5 slows movement; 0.5 to below 1 causes psychotic wandering; 1 to below 1.5 causes catatonia or berserk; 1.5 or higher causes a 20-second collapse. Existing condition strength, eye strain and clone friendly protection are preserved. Reapplying the same health condition refreshes its duration.
- Missing/unavailable conditions now report failure. Chinese and English descriptions explain the mental-state rejection fallback.
- SharinganCybernetics and its project dependency built with zero warnings/errors. 22 compiled-assembly checks passed for tier boundaries, accepted/rejected mental-state branches, failure feedback, native condition refresh and forced/wake/psycast API bindings.
- Verification boundary: mental-state branches used controlled callbacks, and condition refresh used fixture pawns/native objects. Live casting, actual mental-state transitions and full save/load remain untested. No game was launched.


### Training eligibility and legacy direction fixes (2.0.73)
- Chakra training now reads the pawn's Drafted property, matching body training and the draft gizmo. This avoids reading the raw draft controller when another mod changes the effective pawn state. Draft-block messages identify the pawn being evaluated.
- Legacy training directions can no longer make chakra training select Strength, Agility or Endurance. Chakra training selects only Hand-Seal Control, Ninjutsu Control or Nature Mastery, and falls back to another available chakra branch when a branch is exhausted. Body allocations cannot be used as chakra allocations.
- The shared daily 10-point budget and all six growth values retain their existing rules. Chinese and English messages are synchronized.
- Both Release projects built with zero warnings/errors. 18 compiled-assembly checks passed for undrafted/drafted/released pawns, a simulated draft-controller/property mismatch, legacy/valid direction selection and exhausted allocations.
- Verification boundary: the report provided no save, training-menu screenshot or mod list, so the commenter's exact trigger has not been reproduced. Tests used fixture pawns and a simulated compatibility patch. No game was launched; live menus and training jobs remain untested.


### Caster task stalls after clone summoning (2.0.74)
- Fixed Shadow Clone, Multiple Shadow Clone and Water Clone charging repeatedly clearing the caster's path while the original job kept waiting for arrival. Charging now pauses path ticks while retaining the route, movement progress, current job and queued orders. Removing the charge after completion, cancellation or interruption releases path updates.
- Sequential clone generation does not hold the caster's movement, and other pawns are unaffected. The fix covers the shared shadow/water clone charge sequence.
- Both Release projects built with zero warnings/errors. 14 compiled-assembly checks passed for actual Harmony patch binding, retained routes/jobs/queues, multiple and water clones, release after completion/cancellation/removal, generation-stage movement and unaffected pawns. Native StopDead reproduced a cleared path with the job still active. The 18 training checks from 2.0.73 also passed again.
- Verification boundary: fixture pawns and native path/job objects ran the actual patch, with the native tick body replaced by a controlled callback to check pausing and resuming. Full-map navigation, live summoning and save/load remain untested. No game was launched. Reissue the original task once if a pawn is already stuck after an old charge has finished.


### Training menu compatibility with Achtung! draft previews (2.0.75)
- Fixed a merged training menu showing both normal entries and duplicate "undraft first" entries for an undrafted pawn. Achtung! temporarily changes the pawn's draft state to generate both sets, then deduplicates by label. Our normal and blocked labels differed, leaving both sets visible.
- Training actions now appear only in the undrafted set. The drafted preview retains the daily allocation entry, without generating a second set of misleading blockers. Actual ordered training still checks the live draft state. Existing daily budgets, nature-study requirements, reachability and reservations retain their rules. Legacy Building training spots share the fix.
- Achtung! settings and other orders are not modified. Includes the legacy training-direction fix from 2.0.73 and clone charge path-preservation fix from 2.0.74.
- Both Release projects built with zero warnings/errors. 17 compiled-assembly menu checks passed for simulated two-state generation and label merging, either initial draft state, a single set of options, valid budget blockers, known-nature filtering, legacy/new buildings and missing pawns. The 18 training-eligibility and 14 clone-path checks passed again.
- Evidence and boundary: the supplied log shows Achtung! patches, and the local MultiActions.AddColonist implementation matches the duplicate-menu pattern. The supplied player's save/mod combination was not run. Offline checks used controlled eligibility, budget, reservation, translation and non-rendering menu-construction callbacks. No game was launched; live clicks and ordered jobs remain untested.


### Flying Raijin timing and mobile Rasengan formation (2.0.76)
- Second Step now marks the enemy, forms a sphere, teleports beside the target, appears for about 0.1 seconds before one melee attack, then keeps a roughly 0.2-second impact phase. The caster stays at the landing position. Removed automatic return and escape-mark setup; budget and payment include one 15-base-chakra teleport plus the actual sphere cost.
- Arrival and impact run on separate ticks, retaining the existing teleport and impact effects. The previous implementation entered, attacked and returned within one tick.
- Originals and clones can form Rasengan and Odama Rasengan while moving, including Second Step's sphere phase. Current movement jobs and queues remain intact. The orb grows with formation progress and follows the caster when ready.
- Retains the 1.6-second base warmup, training/mastery warmup adjustments, sphere cost/cooldown, damage, knockback and stun. Duplicate formation is blocked. Movement orders preserve charging; other manual orders and existing interruption conditions can cancel it. Unfinished charge progress is saved.
- Chinese and English descriptions/cost tooltips updated. Both Release projects built with zero warnings/errors. 20 compiled-component checks passed for separated arrival/impact, one strike, no return, single-blink budgets, retained movement jobs and queues, manual movement, the actual QueueCastingJob patch, cancellation/interruption and native Scribe progress persistence.
- Boundary: combat, eligibility, native status and rendering callbacks were controlled in offline checks; path advancement was simulated. No game launched. Actual movement, teleport visuals and saved pawn-reference restoration remain untested in-game. Includes the earlier training-menu and clone-caster path fixes.


### Dense perimeter particles for the green Gates aura (2.0.77)
- Removed the fixed green aura render node for Gates One through Six. Native dust and micro-spark particles now form a hollow teardrop perimeter.
- Dense, larger, bright green particles overlap at birth, with additional green glow sparks. Low gates emit 64 per batch, higher green gates 96, and the opening burst up to 192. The dense band follows the caster for 0.2 seconds before particles detach, drift outward, expand and fade over a 0.6-0.8-second lifetime.
- Separate batched rendering caps transient particles at 6000 per map and suppresses duplicate emissions within the same tick. Closing the gates stops new births; old particles expire. Existing green-aura save definitions remain. Gate Seven, Gate Eight, Night Guy and all combat/training rules retain their behavior.
- Chinese/English descriptions updated. Both Release projects built with zero warnings/errors. Offline checks covered the compiled emission entry point, dense hollow births, outward velocities, following/detachment, fade/expiry, map budget, map removal and symmetric geometry. Pawn status and position were controlled; rendering was not exercised.
- Built against locally retained RimWorld 1.6 references. No game launched. Actual brightness, silhouette and rendering in the currently installed 1.7 game remain untested.


### 2.0.78: Gate Seven/Eight perimeter particles and RimWorld 1.7
- Blue Gate Seven and red Gate Eight now use dense, bright dust and spark particles forming a hollow teardrop perimeter. Births remain dense for about 0.2 seconds before dispersing and fading within about 0.6–0.8 seconds. Night Guy retains its separate dash and impact effects.
- Added separate 1.7 folders and .NET 10 assemblies; 1.6 keeps its own assemblies. RimWorld 1.7 requires Harmony 3 for that game version.
- Fixed Water Shockwave attempting to move an already killed or despawned target after damage.
- Fixed the negative uninitialized psyfocus sentinel blocking zero-psyfocus ninja abilities on unlinked pawns. The sentinel is treated as zero only during ninja eligibility checks; vanilla prerequisites, cooldowns and entropy limits remain active. Available ocular power also ignores that sentinel.
- All 86 active abilities have been exercised in an actual RimWorld 1.7.4977 process on an isolated map, together with eye evolution, Rinnegan branches, resources and particle density. Retired Slashing Dance and two Dust Release definitions remain as save compatibility placeholders.


### 2.0.79: Overlapping fire particle optimization
- Fire Annihilation, Dragon Flame, Great Fire Destruction, Flame Bullet, Phoenix Fire and Great Fireball now share map-cell particle layers. Overlapping glow and flame requests keep the larger size, with at most one refresh per layer every six game ticks, including casts from different clones or staggered casts.
- Continuous fire uses existing short-lived glow/flame definitions to avoid accumulating long-lived vanilla glow particles. Uncovered cells retain their effects. Transient caches expire and are not saved.
- Each cast retains its damage, hit detection, ignition, fire/water collisions and steam interactions. Projectile entities remain independent.
- Both 1.6 and 1.7 assemblies built successfully. All 15 offline queue checks passed. The game was not launched and gameplay FPS has not been measured.


### 2.0.80: Sealing arts and overlapping water visuals
- Added seven learnable scrolls, individual icons, bilingual descriptions and a Sealing Arts menu: Reaper Death Seal, Reaper Death Seal: Release, Four Symbols Seal, Eight Trigrams Seal, Tailed Beast Extraction Seal, Five Elements Seal and Contract Seal. All require manual casting.
- Reaper Death Seal sacrifices the original caster and seals both souls against native resurrection. Release frees all recorded seals without reviving the dead and also costs its caster their life. Seal records persist with the save; clones cannot pay either forbidden technique's cost.
- Four Symbols limits chakra to 35% for 2.4 in-game hours; a second application upgrades it to Eight Trigrams. Eight Trigrams limits chakra to 10% and blocks ninjutsu/ocular abilities for 6 hours. Five Elements blocks ninjutsu/ocular abilities for 6 hours. Physical attacks and taijutsu remain available; relevant chakra enhancements are dispelled.
- Contract Seal dispels shadow, water and wood clones, cancels pending summons and prevents resummoning for 12 hours. Real items collected by wood clones are dropped before they disappear.
- Tailed Beast Extraction has a typed host-validation/extraction integration interface. It is explicitly unavailable until the future tailed beast system is connected; ordinary pawns cannot be falsely extracted.
- Water particles now merge by map cell and visual layer, retaining the larger sample with at most one refresh per layer per six ticks. Overlapping water-wall, waterfall, wave, vortex and prison meshes are also coalesced while retaining orientation, coverage and fading. Damage, extinguishing, wetness, conduction, knockback, elemental interactions and flooding remain independent.
- Both version-specific assembly pairs compiled. 64 offline logic/visual/API checks and 76 static definition/source checks passed. The game was not launched and no colony save was loaded or changed. Gameplay casting, save/load and FPS still require in-game verification.


### 2.0.81: Continuous fire seas and impact flames
- Great Fire Annihilation now retains accepted flame cells until its entire stream finishes and then fades, rather than displaying only an isolated moving strip. Existing front-hit and native ground-fire damage remain unchanged.
- Restored glow coverage lost when replacing the native ThrowFireGlow size multiplier. Larger overlapping flame samples bridge cell gaps; warm translucent glow avoids a solid white screen.
- Restored impact flames for Great Fire Destruction (about 2 seconds), Great Fireball (1.2 seconds) and Flame Bullet (1.5 seconds). Flight trails, sustained fields and impacts use separate visual channels so trails cannot suppress hit flames.
- Overlapping clones still share each map-cell/channel entry. Successful water extinguishing clears sustained visual entries. Elemental contact records for a continuous stream last until the stream finishes.
- Both assembly pairs compiled. Passed 17 fire-field logic, 6 native particle-timing, 15 overlap-queue, 31 sealing/water-rule and 18 native-signature checks. The game was not launched and gameplay appearance/FPS still require verification after installation.

### 2.0.82: One Tail through Nine Tails
- Added Shukaku, Matatabi, Isobu, Son Goku, Kokuo, Saiken, Chomei, Gyuki and Kurama as actual animal races with individual anatomy, health, movement and melee attacks.
- Each has three transparent 512x512 directional sprites. Vanilla west mirroring, animal pathfinding, position interpolation and combat drawing handle movement; no frame animation or continuous particles.
- Each beast has one permanent identity per save across maps, caravans and sealed hosts. Generation registers it immediately; duplicate generation and spawn requests are rejected, including native developer actions. The original pawn can travel and reload. Destroying its corpse does not reopen the slot; reincarnation is not included.
- No genders, breeding, ordinary wildlife groups or trade stock. A rare neutral arrival event may bring one unregistered beast from day 20, at least 20 days apart. It enters at the map edge and retaliates when attacked.
- Transformation reuses the existing appearance. Shadow, water and wood clones cannot duplicate beast creatures.
- The extraction bridge releases the original registered entity. A full player-facing jinchuriki sealing workflow, chakra cloaks, Tailed Beast Balls and signature beast arts are not included. Unsealed pawns cannot be extracted.
- Both assembly pairs compile. Isolated checks cover real Harmony application, native Scribe serialization, unique identities, XML fields, anatomy references and hit coverage. All 27 sprites and bilingual text were checked.
- RimWorld was not launched and player saves were untouched. In-map spawning, movement, combat, appearance and FPS require gameplay verification.


### 2.0.83: Tailed beast missions, genjutsu control and host sealing
- New beasts can only originate from the special Tailed Beast Manifestation quest. Accepting creates a site 2-8 world tiles from a player settlement; entering generates an independent map containing exactly one designated beast. Offered quests reserve their beast and expire after 10 days.
- Removed direct colony arrivals and blocked ordinary wildlife, traders, breeding and standard developer pawn generation. Existing save identities are preserved. Re-entering an encounter restores the original entity rather than generating another; an entered site with a living beast is retained if its quest is abandoned.
- Taming cannot succeed. An actual tame command or native recruitment attempt provokes a rampage; hovering does not. Damage also enrages the beast, without repeatedly resetting an existing chase.
- Mangekyo, Eternal Mangekyo or Rinnegan eyes can control beasts with Sharingan genjutsu or Hypnosis Eye. Tsukuyomi and Kotoamatsukami use the same beast-specific control; their original behavior for ordinary targets remains.
- Control lasts 6000 ticks (100 seconds at normal speed), provides movement/attack orders, and restores the original faction including a null wild faction when it ends. Loss of the controller also ends control and resumes the rampage.
- Cast Four Symbols Seal on a controlled beast, then choose an allied human host within 6 cells. It can be the caster or another nearby human; clones cannot be hosts and a host cannot hold two beasts. Health shows the sealed beast. Tailed Beast Unsealing releases the same original entity.
- Sealing completes the mission; death or loss of the original beast fails it without replacement. Ordinary-target chakra suppression and other seals remain intact.
- Movement speed is 9-13, base health scale 180-340, regeneration up to 24 nonpermanent injury severity per 60 ticks. A melee hit deals 50% base melee damage (minimum 30 blunt) to other pawns/buildings within 3.5 cells, without hitting the primary target twice or going through walls. Controlled splash excludes allied factions.
- Both assembly pairs compiled. Native objects, actual Harmony application, Scribe, mission reservation/outcomes, control expiry and uniqueness regressions passed. English and Chinese content is synchronized.
- RimWorld was not launched and player saves were untouched. Real encounter generation, movement/control/sealing and area damage still require gameplay verification.


### 2.0.84: Tailed beast texture loading and giant scale fix
- Fixed missing-texture markers for all nine beasts by placing all 27 directional sprites inside each version folder actually selected by LoadFolders (1.6 and 1.7). Both living and desiccated graphics are covered.
- Increased every beast's draw size sevenfold to 35-47.6 cells. Son Goku uses 40.6 cells, following the scale marked in the feedback screenshot. Transparent margins make the visible silhouette slightly smaller.
- Existing beasts use the corrected graphics after reloading. Identity, uniqueness, quests, combat stats and sealing are unchanged.
- Verified version-aware texture resolution, PNG alpha, scale and deployed file equality. All four assemblies are unchanged.
- The game was not launched and player saves were untouched. Actual map appearance still needs in-game confirmation.


### 2.0.85: Original beast scale, battle roar and ranged air projectiles
- Restored all nine beasts to their original 5-6.8 cell draw sizes while retaining the corrected version-local textures. Existing beasts update after loading.
- In combat, beasts roar with a native giant-animal angry sound and an expanding 0.6-second pressure wave. Visible enemies within 10 cells are stunned for 1.5 seconds; cooldown is 15 seconds. Controlled beasts exclude their faction.
- Visible distant targets at 5-38 cells trigger a 0.75-second charge, followed by a native air projectile with Vacuum Bullet trails, an air-puff body and impact pressure wave. Cooldown after launch is 4 seconds. The projectile travels across the map, respects native interception/shields, and deals 90 blunt damage with 0.65 base armor penetration.
- Area melee is retained at close range. Neutral wild beasts do not cast at visitors without combat; controlled beasts attack hostile targets or explicitly ordered targets, excluding allies.
- Cooldowns, charge timing and target references persist. Dead, downed, stunned, sleeping or unspawned beasts cannot fire. Invalid, obstructed or departed targets cancel charging.
- Both 1.6 and 1.7 assembly pairs compiled. Native projectile flight math, damage parameters, Scribe, texture paths and quest/uniqueness regressions passed.
- The game was not launched and player saves were untouched. Actual map AI, audio and animation still require gameplay testing.


### 2.0.86: Shinra Tensei range and fading shockwave
- The standard active Shinra Tensei attack travels 48 cells instead of 24 with twice the wave width. Target selection range increases from 24.9 to 49.8 cells.
- The visible wave continues approximately 24 more cells beyond the attack edge, slowing and fading smoothly over 1.5 seconds. This trailing visual does not extend damage beyond the doubled attack phase.
- Origin and map are captured at launch, so caster movement or teleportation cannot drag the existing wave. Per-target single-hit tracking, cooldown, cost and damage per hit remain.
- Pressure and dust visuals are emitted at a fixed interval with smooth trailing opacity. Chinese and English descriptions are synchronized.
- Both 1.6 and 1.7 assembly pairs compiled. 23 production-profile/native-launch checks passed for range, width, travel, fading, slowing, damage phase and fixed origin.
- The game was not launched and saves were untouched. Actual map rendering remains untested.


### 2.0.87: Jinchuriki, beast chakra and rampage
- Sealing grants species-specific host bonuses, a separate beast chakra bar and rage bar. Enable Draw beast chakra to spend the reserve before personal chakra for ordinary ninjutsu and ocular costs. Trained capacity is unchanged; clones cannot copy the reserve.
- Capacities for tails 1-9: 600, 500, 400, 700, 650, 450, 350, 1800, 5000. Automatic recovery per second: 2, 6, 0.8, 3.5, 3, 1.8, 2.5, 10, 25.
- Shukaku has high armor; Matatabi has +30% movement and melee burning; Isobu has very high armor and -20% movement; Son Goku has +70% melee damage and a periodic burst. Kokuo gains a path-based Boil Release charge with an area impact and stun. Saiken has a small reserve and toxic resistance. Chomei has the smallest reserve, movement/Wind bonuses and an air shot.
- Gyuki supports sustained combat and can sacrifice a manifested chakra tail plus 160 beast chakra to heal up to 80 injury severity. Ten-second cooldown; one chakra tail regrows every 20 seconds, up to eight. No host limb is removed.
- Kurama grants 5000 reserve, 25/second recovery, Yin-Yang perception/vitality bonuses, 2 injury healing/second, up to 150 chakra transferred to a same-faction ally within 12 cells, and hostile-intent sensing within 32 cells. Transfers conserve energy and build rage.
- All hosts gain Tailed Beast Balls with a one-second charge and native projectile flight, interception and explosions. Range 50; minimum safe target distance is blast radius plus three cells. Gyuki and Kurama can fire up to three shots 0.33 seconds apart, paying per shot, with a three-second post-volley cooldown. Gyuki: 900 damage/radius 10; Kurama: 2500 damage/radius 16. Blasts can hit allies.
- Drawing chakra raises rage by amount/capacity x 80 plus amount x 0.01. After five seconds without drawing, rage decays by 0.5/second. At 100 the host loses control, runs native berserk AI, emits dense red chakra steam and fires random balls. Rage decays by 2.5/second during rampage, allowing recovery after at least 20 seconds and rage at or below 25. Random shots do not trap the host in endless rage.
- Strong seals suppress the reserve and ball skills. Dead, downed, sleeping, stunned or unspawned hosts cannot fire. Rampage retains the original sealed beast without generating a second entity.
- Resource, rage, toggles, charge/volley timing, cooldowns and chakra tails persist through Scribe. Old host markers migrate; extraction removes host bonuses/access while retaining the original beast's remaining reserve, preventing free refills on resealing.
- Both assembly pairs compiled with zero warnings/errors. 227 host resource/payment/native-Scribe/stage/Harmony/schema checks, 38 quest/uniqueness regressions and 18 sealing interface checks passed.
- The game was not launched and player saves were untouched. Actual map UI, migration, charging, explosions and rampage AI still require gameplay verification.


### 2.0.88: Tailed Beast Ball presentation and stale host fix
- Removed-seal hosts immediately lose reserve access, skills and bonuses. Access now requires a real active host marker and the original living, unspawned beast. Native marker removal unlinks the host and cancels rage/queued attacks; periodic reconciliation catches external edits.
- Loading clears stale 2.0.87 host links rather than recreating deleted seals. Valid legacy seals still migrate safely. The original beast identity and remaining reserve are retained without duplication/refill. Player save files were not edited.
- Balls now use a persistent opaque black sphere with a purple rim, highlights and a rotating energy ring, rather than faint dark smoke. Diameters: 3.8 cells normally, 5.2 for Gyuki, 6.2 for Kurama. The sphere grows during condensation and remains clear in flight with a purple wake.
- Initial charge is 8 seconds, Gyuki 10, Kurama 12. Blue-violet/crimson particles continuously converge into the center and expire there. Subsequent volley shots condense for one second each. Charge start/duration persist; legacy pending shots initialize the new charge without paying the first cost again.
- Real base damage is multiplied by four and blast radius by 1.8, retaining species rankings, chakra costs and rage rules. Gyuki: 3600/radius 18. Kurama: 10000/radius 28.8. Range remains 50, with minimum targeting distance adjusted to the larger blast.
- Native flight speed changes from 45 to 30 for clearer travel. Impacts add a large flash, expanding pale-gold/orange pressure rings and dust, fading over roughly three seconds. Native projectiles/explosions still own actual collision and damage.
- Meshes/materials are shared; sphere visibility does not depend on native fleck quotas. Nearby impact visuals coalesce with at most 12 active groups, without coalescing damage or creating particles/meshes per rendered frame.
- Both assembly pairs compiled with zero warnings/errors. 241 host/removal/load/migration/payment/Scribe checks, 51 presentation/math/geometry checks and 38 mission/uniqueness regressions passed.
- The game was not launched. Checks were offline native objects and production code; real map rendering, explosions and performance remain untested.


### 2.0.89: Fire presentation correction
- Reviewed the player's 56-second recording: Great Fire Annihilation formed bright tiled squares, while several impact areas mainly showed isolated sparks instead of continuous flames.
- Shared flame bodies now use animated, explicit flame-shaped geometry with orange-red borders, golden cores and transparent vertex-color edges. Repeated BlastFlame quads are no longer used to fill the fire sea.
- Flight, stream and impact samples merge into one visible surface per cell regardless of clone count. Existing stream footprint, progression and duration remain intact.
- Existing tracked, living vanilla fires receive a visible flame body for as long as they actually burn. Vanilla Fire still controls fuel, spread, heat, rain and firefighting; extinguished ground is never reignited by this renderer. Existing fire records also work after loading.
- Reusable meshes group up to 256 cells and update contours every three game ticks. Off-screen surfaces are culled; moving the camera while paused refreshes the visible area. Water clears all visual channels for its cell, and map removal releases meshes.
- Only three fire presentation source files changed. Both versions' ability definitions and all damage, collision, elemental interactions, clone decisions, sealing and beast source remain byte-identical to installed 2.0.88.
- Both assembly pairs compiled with zero warnings/errors. 17 production geometry/state checks, 17 continuous-stream/impact checks and 15 overlap queue checks passed.
- An offline preview used production triangles and vertex colors, not an in-game screenshot. The game was not launched and saves were not edited. Real map rendering and FPS remain untested.


### 2.0.90: Restore tailed beasts after cancelling Chibaku Tensei
- Captive references are removed only after the original pawn is confirmed present or safely accepted by world-pawn storage. Rejected/throwing releases retain ownership for retry; recursive destruction callbacks cannot release the same pawn twice.
- Captives are retained by vanilla WorldPawns while cores save references. Legacy deep chibakuSealedPawns data is read and migrated, avoiding duplicate pawn bodies conflicting with save-wide beast identities. Map/position links are refreshed when the core spawns.
- All nine beasts retain their core, return map/cell and pending release state. Cancellation restores the original instance, retaining identity and reserves. Ordinary core despawn retains captivity; destruction can trigger persistent registry retries once per second.
- Landing cells avoid buildings and other pawns. If blocked, the core and records survive for retry; rubble/building restoration runs only once. Re-entering a beast quest map cannot pull a beast out of a different active core.
- The built-in isolated save diagnostic now writes one pawn body plus the core reference. Ability definitions, damage, fire presentation and other combat code retain 2.0.89 behavior.
- Both assembly pairs compiled with zero warnings/errors. 11 release-queue checks, 81 native beast identity/core/Scribe checks and 241 host/resource/sealing regressions passed.
- The game was not launched and player saves were not edited. Checks did not execute a real map spawn or combat. For an unsaved disappearance, reload a save from before the loss after installing.


### 2.0.91: Compact resources, shared clone commands and Beast Balls
- Stamina, chakra, nature energy, beast chakra and rage now share one 240x75 panel with two to five rows as applicable. Hover each row for details; stamina/chakra rows still open daily training. A clone-containing multi-selection combines resource panels into one with aggregate values and an explanatory tooltip.
- Multi-selected shadow, wood and water clones, including mixed owner/clone selections, show only abilities common to every selected member. Ninjutsu, taijutsu, Rasengan and ocular commands group by definition; elemental submenus use the same intersection. Gate-dependent moves remain hidden until their required gate is open. Cooldowns/resources do not remove ownership from the intersection; group casts skip currently unavailable members. Single selection and ordinary non-clone selections retain existing skill behavior.
- Beast Ball targeting range increases from 50 to 120 cells. Native projectile speed increases from 30 to 90, three times its previous value. Targeting draws the outer range and the existing blast-radius-plus-three minimum distance. Damage, blast radii, initial 8/10/12-second condensation and per-shot costs are retained.
- Kurama's single Beast Ball button now offers a single shot or a three-shot volley. Single mode queues one ball; volleys queue up to three. First charge remains 12 seconds, subsequent shots one second. Each ball spends 500 beast chakra and adds rage separately; insufficient reserve stops the volley. Existing default volley callers remain supported.
- The main ball is a dark, volume-shaded chakra sphere with flowing surface variation and an irregular animated silhouette, replacing the bright purple ring/orbit appearance. Thirty persistent spherical bubbles (24 blue, six crimson) gather into the core, with both color families distributed throughout the convergence cycle. Bodies/bubbles share cached meshes/materials and do not rely on native smoke-fleck quotas.
- Every actual launch plays the existing Shinra Tensei sound, SC_ShinraTenseiSound. The launch sound does not play during condensation.
- English and Chinese resource labels, firing choices, help and range prompts are updated with no duplicate language keys. Previous fire and Chibaku beast-return fixes are retained.
- Both assembly pairs compiled with zero warnings/errors. 62 production geometry/convergence/native-ability-intersection/layout/schema checks and 241 host/resource/payment/sealing/Scribe regressions passed. Offline previews used the actual mesh/color output and resource row layout.
- The game was not launched and player saves were not edited. Previews are not in-game screenshots; real map UI, audio and animation remain untested.


### 2.0.92: Beast Ball minimum distance and beast footing
- Beast Balls require at least 30 cells of distance and a further 20-cell margin beyond the blast radius: 38 cells for Gyuki, 48.8 for Kurama, and 30 to 30.8 for the others. Target selection, the inner targeting circle, rejection text and each shot's final warmup check share this rule.
- Rampaging hosts choose random targets over the updated valid distance range. Direction/distance sampling avoids the native radial-cell table limit and keeps Kurama able to find distant targets.
- Foot anchors are calibrated separately for 27 existing south, north and side sprites across all nine beasts. The real map cell now sits below the standing body. This is a rendering offset; pathfinding and collision coordinates are unchanged. Portrait and lying poses do not receive the standing displacement.
- A dedicated beast render tree fixes root/body rotation, displacement and animated scaling to stop sprite wobble, while retaining movement, facing, native wound and firefoam overlays.
- English/Chinese distance help is updated. Both assembly pairs compiled with zero warnings/errors. 49 native rendering/footing/distance checks and 62 Beast Ball mode/mesh/shared-clone-command/layout regressions passed. All existing texture files match the previous release byte for byte.
- The game was not launched and player saves were not edited. Real-map footing, movement and combat remain untested.


### 2.0.93: Restore normal animal centering for tailed beasts
- Remove the extra foot displacement and directional anchors introduced in 2.0.92. Tailed beast graphics now use the standard centered animal placement used by thrumbos, correcting the low selection position and scene occlusion caused by the large displacement.
- Retain fixed root/body rotation and displacement, with animated scaling disabled. Normal movement, facing and existing sprite sizes are preserved.
- Keep the Beast Ball distance rule: at least 30 cells and 20 cells beyond the blast radius; Gyuki requires 38 cells and Kurama 48.8 cells.
- Both assembly pairs compiled with zero warnings/errors. 33 native-animal alignment comparisons, facing/portrait/lying pose, steady-scale and distance regressions passed. A comparison with the 2.0.92 package limits changes to positioning code, anchor definitions and corresponding DLLs; existing textures, other skills, resources and damage code are unchanged.
- The game was not launched and player saves were not edited. Real-map occlusion and appearance have not been tested in-game.


### 2.0.94: Halve Great Fire Destruction's footprint
- Reduce the base fire-field radius from 10 to 5 cells. Ignition, initial area damage and ground-impact flame visuals use the same smaller footprint; growth and rain modifiers still apply.
- Clone targeting uses the same 5-cell base radius to estimate area coverage. English and Chinese ability/scroll descriptions are updated.
- Includes the pending 2.0.93 centered beast placement fix, retaining steady sprites and the longer Beast Ball minimum distance.
- Both assembly pairs compiled with zero warnings/errors. Source and definition scope were compared with the 2.0.93 package; initial damage per target, chakra cost, cooldown and casting range are unchanged.
- The smaller footprint applies to new casts after updating. Existing native fires continue their normal burning and spreading. The game was not launched, saves were not edited and real-map combat remains untested.


### 2.0.96: Fix Edo Tensei vessel selection and ritual flow
- Step one explicitly selects a humanlike corpse. Step two accepts an adjacent living humanlike vessel or a different humanlike corpse in a different cell. The caster, original corpse, animals and other reanimations are rejected. Ritual targets bypass attackable-item filtering. The second cursor starts on the following UI update after the first targeter finishes, including while paused.
- The caster approaches and channels for four seconds after choosing both targets. Cancellation, interruption or displaced targets spend no original bodies, chakra or cooldown. Completion spends the existing 150 chakra and starts cooldown. The original vessel drawing sinks for 45 ticks, then the coffin rises for 90 ticks; opening is disabled until fully raised.
- The selectable coffin is a real native ThingOwner container with an Open coffin command. The held pawn is deeply saved with the coffin; rise timing and the sinking-vessel reference persist. External coffin removal releases its contents first.
- Reanimated chakra payments no longer deplete the reservoir, covering ninjutsu, direct chakra costs and ocular focus conversion. Original capacity remains finite for growth/control comparisons. Lethal settlement is still intercepted for roughly three-second reconstruction, without granting immunity or free costs to ordinary pawns.
- Record the original revived target capacity. The caster must be strictly above it: equal or weaker casters immediately lose control when the coffin opens, removing the body from the player faction. Later loss of suppression, the caster or upkeep also ends control without deleting the immortal body. Existing control limits and upkeep remain.
- English and Chinese ability, coffin, status, job reports and prompts are updated. Both assembly pairs compile with zero warnings/errors. 45 native selection/payment/holder/Scribe/Harmony-application checks and 241 host/seal/resource/payment/save regressions passed.
- The game was not launched and player saves were not edited. The full ritual, visual sinking/rising, coffin opening and map combat remain untested in-game.


### 2.0.97: Edo souls, paper reconstruction and prepared summons
- Bodies no longer need to touch: use different cells within 12 cells of each other. Ritual selection range is 16 cells. Living humanlike vessels and other humanlike corpses work; animals, the caster and existing reanimations remain excluded.
- Clicking Edo Tensei opens a mode menu. Direct reanimation produces the body at the vessel position after the four-second channel and paper reconstruction, without showing a coffin. Prepare for later stores the same prepared person under the caster without occupying an active control slot.
- During condensation a soft blue soul rises from the identity corpse and follows an arc into the vessel. Irregular gray-white paper sheets gather over the body in the latter phase. Cached meshes are used and temporary paper meshes are cleared after completion/cancellation.
- Click the ability again to see prepared names belonging to the caster. Select a name, then an empty cell within 30 cells to raise a coffin; open it to release the person. No additional sacrifice or preparation payment is needed. Deployment transfers the stored body into the coffin and removes its record only after success, avoiding duplicates and loss after cancellation.
- Replace the oversized flat brown lid rectangle with a shaped coffin mesh, rim, separate planks, grain and metal straps.
- Prepared bodies are held deeply by a game-level native ThingOwner and name records reference the same bodies. They persist across maps/saves. Older saved channel jobs without a mode default to direct reanimation; previously created coffins still open normally.
- English/Chinese menus, mode and name labels, range and deployment prompts are updated. Existing immortality, unlimited chakra payment and original-capacity control rules remain.
- Both assembly pairs compiled with zero warnings/errors. 73 native selection/payment/Scribe/Harmony application/storage ownership and transfer/failure retention/mode compatibility/production geometry checks passed. Offline previews rendered actual production geometry.
- The game was not launched and player saves were not edited. Previews are not in-game screenshots; the full ritual, save/redeploy flow and visuals remain untested on a real map.


Command deck 163: all six training values are displayed. Built-in categories can be hidden/restored and custom folders dissolved without losing skills. Per-pawn smoke, flash and tag targets default to 10 each (zero disables). Safe, undrafted colonists replenish from real home stock. All three consumables weigh 0.1 kg each.

