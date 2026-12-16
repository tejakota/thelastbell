# LAST BELL

A third-person 3D street-fighting game in C# using **raylib** (via the Raylib-cs bindings).

Arjun, a school student, stood up for his friend Kabir and knocked Vicky, the local rowdy, into the dirt in front of everyone. Now Vicky has called up his whole gang. It's one boy against all of them, on a clock. If the timer hits zero before the gang is down, **the Master** walks in. He is Vicky's boss, and the fight against him is live and nearly unbeatable.

Everything is generated from code: characters, arenas, lighting, shadows, sound effects and music.

---

## Build & run

Requirements: the [.NET 8 SDK](https://dotnet.microsoft.com/download) on Windows, Linux or macOS.

```bash
cd LastBell
dotnet run -c Release
```

The first build downloads the `Raylib-cs` 8.1.0 NuGet package, which includes the native raylib 6.0 library for your OS.

Linux needs the usual OpenGL and X11 libraries (`libgl1`, `libx11-6`, `libxrandr2`, `libxi6`, `libxcursor1`, `libxinerama1`) and a sound device for audio. If there is no audio device, the game runs silently.

Why raylib and not Stride? Stride is built around its own editor and asset pipeline, so you can't generate a whole game from code with it. raylib gives direct control over meshes, shaders and the frame loop, which this project needs for procedural skinned characters, shadow mapping and a fight-reactive camera.

---

## Controls

| Action | Keyboard / mouse | Gamepad |
|---|---|---|
| Move | W A S D | Left stick |
| Sprint / walk | hold Shift / hold Alt | hold LB / tilt the stick gently |
| Camera | Mouse, or arrow keys | Right stick |
| Punch (jab, cross, hook, uppercut) | J / left mouse | X |
| Kick (push kick, or roundhouse mid-combo) | K / right mouse | Y |
| Block (tap just before a hit to parry, then punch or kick to counter) | Ctrl, C or L | RB / RT |
| Settings (graphics) | title menu or pause menu | |
| Focus strike: slow motion + close-up | hold Q, then punch or kick | hold LT, then attack |
| Dodge roll | Space | A |
| Pick up / throw weapon, grab a brick | E | B |
| Stomp a downed thug | Punch while standing over him | |
| Pause | Esc or P | Start |

---

## How it plays

- **The clock.** Easy gives you 4:00, Normal 3:00, Hard 2:20. The last 30 seconds bring a heartbeat and tense music. At 0:00 the Master arrives.
- **The gang.** They come in through the doors, gates and stairwells in waves. They circle you, take turns attacking (two at a time on Normal), flank, block, taunt and pick their moments. There are four types:
  - **Thug**: the basic gang member.
  - **Chain-snatcher**: fast and fragile.
  - **Pehlwan**: heavy, and shrugs off jabs.
  - **Lathi-wala**: armed, with long reach. He drops his weapon when he goes down.
- **Vicky** watches with his arms crossed. He shoves you away if you rush him, and steps in once his boys are down. At half health he calls for two more men. Put him down and you win.
- **The Master** fights you live with his own AI. He walks in, the surviving gang forms a ring and shoves you back in if you try to run, and he blocks, grabs and throws you, hits for a third of your health and stomps you when you're down. You can land hits on him, but he can't be put down.

### Motion-captured movement

Strikes, hit reactions, knockouts, getting up, the fighting stance and walking come from the Mixamo captures in
`tools/blender/mixamo_clips/`, retargeted onto the game skeleton (see "Motion clips" below):

| In the game | Capture | Notes |
|---|---|---|
| Fighting stance (everyone) | Punch_Combo, first frame | orthodox, bladed: left foot and shoulder lead; breathing added |
| Jab / gang quick punch | Punch_Combo (lead-hand jab) | |
| Cross / gang punch | Cross_Punch | |
| Hook, Brawler haymaker, Vicky's haymaker, Master's hook | Hook_Punch | |
| Uppercut | Uppercut (lead hand) | |
| Push kick, spin kick, gang kick | Mma_Kick | |
| Master's body blow | Elbow_Punching | |
| Throwing a held item | Throw_Object | |
| Vicky's flip kick (new move) | Flip_Kick | travels ~1.6 m through the air under its own root motion |
| Flinch from a head shot / body shot | Taking_Punch / Hit_To_Body | the reaction springs still add on top, so repeats differ |
| Getting up | Crouch_To_Stand | after a researched sit-and-crouch / hands-and-knees phase (below) |
| Walking (out of a fight), stepping forward / backing off in a guard | Walking / Walking_Backwards | phase-locked to the distance covered |

Every attack's frame data (startup, active, recovery) is taken from its capture. Clip rotations are layered per body
part, so the procedural systems still work over them: hit springs, fatigue and injury hunch, guarded running,
turning steps and strafing footwork. Stagger and blocking stay procedural.

### Physics of a blow, a fall and getting up (from published measurements)

| What | How it works | Source |
|---|---|---|
| Blows reach the body | Each strike's contact point is measured on the game skeleton. During the wind-up the striker steps in (or back) and turns so the knuckles / instep / elbow arrive at the skin of the target's head or chest, measured from the target's current pose. A hit counts only if the limb is really there, at the right height. | Autotest measures the gap at each connecting blow |
| Moment of contact | The fist meets the target still moving, at ~78 % of its peak speed | lead straight punch: 5.56 vs 7.16 m/s (PMC9798280) |
| Strike speed | Playback speed of each capture is set so the contact speed matches measurements: jab and uppercut 6.1 m/s, cross and hook 7.7 m/s; kicks 7-9.5 m/s | Adamec et al. 2021 (fist punches); Corcoran et al. 2024 review (kicks 5.2-18.3 m/s) |
| Momentum | Momentum = effective mass x contact speed: punches 2.8-2.9 kg (~17-23 N·s), turning kick ~19 % of body mass, front kick ~22 kg. The whole body takes momentum / mass (a punch moves a 68 kg man ~0.3 m/s, a kick ~1-2.5 m/s). | Walilko et al. 2005; Adamec et al. 2021; Gora et al. 2024; Wasik et al. 2025 |
| Weapons | A swung stick or pipe: the shaft turning about the hands has an effective mass I_grip / r^2 at the contact point, plus the arm behind it; the contact point moves at the tip speed scaled to its radius; a bounce adds (1 + e). Lathi 0.6 kg, 22 m/s at the tip: ~16 N·s; steel pipe 2.5 kg, 16 m/s: ~29 N·s. They hurt far more than they push: no more sliding back a metre and a half. | stick strikes ~24 m/s for men (Muggenthaler et al. 2018); police lathis 0.2-0.45 kg |
| Head and trunk | The blow is an angular impulse r x J about the joint the part turns on: the head (5.8 % of body mass) about the base of the neck, the upper body (~49 %, centre ~0.30 m above the hips) about the hips. They start turning at w = (r x J) / I and the neck and trunk muscles pull them back (neck ~18 rad/s, trunk ~8 rad/s, damped): a jab turns the head ~18 degrees and the trunk ~7, a haymaker 32 and 25, a body kick doubles him over 34 degrees. | segment masses de Leva 1996; head kinematics of punches Walilko et al. 2005 |
| Stepping or not | A push that carries the extrapolated centre of mass (position + velocity / sqrt(g / l)) past the feet has to be caught with steps - he stumbles in the direction of the push; a smaller one rocks the body while the feet stay put | Hof et al. 2005 |
| Reflexes | ~80 ms after a hit the protective response: chin tucks, knees and shoulders dip, the forearms come up to cover the side the blow came from; a body blow curls him over his ribs; an overhand stick makes both forearms go up over the head. With real pain (a weapon, a hard kick) a hand then goes to where it hurts. The cover fades out after the stun rather than snapping back. | startle / protective responses within ~65-120 ms (StartReact studies, SCM reflex) |
| Standing balance | A standing body's lean is a bend at the hips, not the whole body tipping like a plank. Every frame the centre of mass (de Leva segment masses on the mesh-fitted body parts) is checked against the soles on the floor; when a lean or a reaching limb carries it out, the body turns about the ankles (the ankle strategy), feet flat - at most 5 degrees forward/back and 3 sideways, as real ankles can; beyond that a person steps or bends at the hips. (It used to tip the body up to 20 degrees, which lifted the other foot: a man standing on one leg.) A man standing still counts both feet as his base even when one carries less weight. A moving body may lead its feet in the direction it travels. | Hof et al. 2005; balance strategies |
| Sliding to a stop | Feet brake with constant (Coulomb) friction: braced ~0.6 g, stumbling ~0.4 g, body on the floor ~0.45 g | |
| Falling | The body falls as a rigid pendulum about the feet (theta'' = g/L sin theta), started by the blow's momentum, the knees giving way. It reaches the floor ~0.8 s after balance goes. Conscious: chin tucked, squat, hands out ~0.2-0.3 s in. Knocked out: fencing response (one arm extended, the other flexed), no protective reaction. | pre-impact ~0.7 s, first 0.2-0.3 s passive (Frontiers in Neurology 2018); hands out in all induced falls (Hsiao and Robinovitch); fencing response (Hosseini and Lifshitz 2009) |
| Getting up | From the back: sit up with hands behind, draw the feet in, shift the hips forward over them into a crouch ("Sit and Crouch", the young adults' preferred strategy). From the front: push up to hands and knees first. Then the captured crouch-to-stand. ~1.8 s. | Alexander et al. 2000 |
| Solid bodies | Bodies, limbs and held weapons are masses and never pass through one another - standing, falling, lying or getting up. Whole bodies: every pair is kept apart by its body parts (as rows of spheres), not by a circle round the feet; who gives way follows mass and friction (a body lying on the floor is held along its whole length and moves least, one getting up more, a standing man most). Limbs: every arm and leg, along its whole length, is checked against every other body each frame, for all fighters together before anything is drawn (two rounds, so each sees the others' adjustments), and moves just enough to rest on the surface; what an arm cannot clear, the bodies give way to. Live match: two bodies more than 3 cm into each other in 0.2 % of frames, deepest 7 cm (a guarding forearm on a staggering man's chest; 19 % of frames before). The arena is solid too: crates, racks, carts and the forklift, the walls (3 m) and the rooftop parapets (1 m) - open only where the arena is open (a doorway, the stairs, the gaps at the roof's edge, the ends of the street). Bodies, every limb, held sticks, items lying on the floor and rolling barrels are kept out of them: live match, at most 0.4 cm. Men walking in through a doorway already bump into crates (they stop where a crate holds them and join the fight from there) and other men. Also: Each body part (head with face and jaw, neck, chest, belly, hips, upper arms, forearms, hands, thighs, shins, feet) is an ellipsoid fitted to the sculpted mesh's own vertices for that bone, enclosing 99 % of them. A stick, pipe or bat is turned about the grip until it rests on the holder's own head, shoulder or body, on anyone it strikes, or on the floor, instead of entering them. A fist or foot that would end inside another body has its elbow or knee bent (the shoulder or hip draws back when that is not enough) so it stops on the surface. A fist or foot strikes only one body. | Autotest logs, live match: sticks would enter a body by up to 9 cm, after the fix at most 1 cm; fists and feet up to 12 cm, after the fix 0 cm; blows that connect land 0.9 cm from the skin on average |
| On the floor | Every pose is placed so its lowest point (heel, toe, top of the foot, knee, hand, buttocks, chest, head) rests on the floor - no sinking, no floating. Lying face down the feet stretch onto their tops. | |

The Stunned capture is no longer used for knockouts: it always stumbles ~1 m back and turns 194 degrees, whatever hit
the fighter, which breaks momentum. Knockouts use the pendulum fall instead.

### Sound: music and effects (voices optional, off)

The game plays its own effects and the fight music, as in the earlier versions. The attempt at recorded and
synthesised human voices (moans, grunts, breathing) did not sound natural enough, so it is off; it stays in the code
for anyone who wants to work on it: `Sfx.Voices = true` turns on the voices below, `Sfx.Recorded = true` the recorded
CC0 takes in `assets/sounds` (every source is in `assets/sounds/CREDITS.txt`). With them on:

| When | What you hear |
|---|---|
| Throwing a punch | breath forced out through the teeth ("tss"), a voiced grunt ("hah!") on big swings and kicks |
| Hit on the head | a short, high, rough "uh!" |
| Hit in the body | the air knocked out, "oof" |
| A stick, a pipe, a hard kick | a loud rough cry of pain, rising then falling |
| Hitting the floor / lying hurt | "ugh", then a long low groan; getting up with a groan or a grunt of effort |
| Arjun, as the fight goes on | his breathing - heard from ~105 bpm, harder and louder as his heart climbs; a sigh when an exchange is over |
| Blocking | a sharp exhale |

Pain sounds get higher, louder, longer and rougher the worse the hurt, and effort grunts rise in pitch as he
tires - as in recorded pain vocalisations (Lautenbacher et al. 2017; Anikin et al.) and in tennis grunts (Raine,
Pisanski and Reby 2017). Each man has his own voice (a teenager's for Arjun, deeper for the Pehlwan and the
Master); sounds come from where the fighter is, quieter with distance. An unconscious man makes no sound.

### The lathi

A lathi is ~1.5 m (police) to 2-2.4 m (lathi khela) long; police lathis are specified at 2.5 cm across, and the
game's bamboo is 2.8 cm. With a long stick the overhand blow is the main strike, and baton manuals teach carrying it
outside the arm, ready for a one-handed strike.

- **Grip.** A power grip fitted to the sculpted hand mesh itself for each handle thickness (lathi, pipe, plank, bat,
  shovel - `GRIP_FIT=1`): every finger bone's skin rests on the handle, the palm on it, no skin inside it, the joints
  in the measured power-grip pattern (knuckle 20-90 degrees, middle joint 30-110 and flexed most, end joint 0.5-0.8 of
  the middle one); the thumb closes over it. The stick is held at the angle it really leaves a fist: 69 degrees from
  the forearm with the wrist straight, 34 with the wrist snapped.
- **The arm that swings it.** The stick arm has the joints a real one has: shoulder (raise, lift out, turn), elbow,
  wrist (cocked toward the thumb / snapped toward the little finger, +22 / -35 degrees) and the forearm turning the
  palm up or down (+-80). Each key of a swing is solved (`STICK_IK=1 --gallery out/`) for where the hand is and which way
  the stick points, inside those ranges, with neither the stick nor the fist inside his own body, instead of being
  guessed as joint angles - guessed angles made the stick flip and drop down the back.
- **Ready.** Hand in front of the right shoulder, stick up and back.
- **Overhand blow.** Cocked back over the shoulder beside the ear; the hand leads forward over the top while the stick
  still points back (it lags, like a whip); then the stick turns over the top and lands - with a 1.5 m stick held at
  its end the head is struck while the stick still rises from a hand at chest height; it follows through down and
  across to the left hip. The segments start in order, trunk, shoulder, elbow, wrist (the kinetic chain).
- **Speed of the blow.** The lift to the chamber is quick, and the downswing is fast and short: about 0.2 s from the
  wrist starting forward to the hit. Lathi-wala: 0.4 s from the start of the lift to the hit, recovery 0.4 s. Arjun's
  overhead: 0.34 s, recovery 0.32 s. The stick is fastest *at* the hit and carries its speed on through the target
  into the follow-through.
  - **Speeds at the hit** (the striking point, ¾ of the way out, measured with `SWING_TEST=1`): lathi ~29 m/s, Arjun's
    overhead ~31 m/s, the heavy pipe's flat swing ~17 m/s. Stick strikes by men reach ~24 m/s (Muggenthaler et al.
    2018).
  - **What was wrong before.** The stick peaked about 25 ms *before* the hit and arrived at half that speed. It eased
    into the contact pose and then braked to a crawl for the follow-through, so a blow looked like a tap.
  - **Follow-through.** The arm now carries on down and on, and the forearm turns only a little further. Before, it
    swung to a far-off key and the stick flipped upright for a frame just after contact.
- **The blow, as it really lands (re-solved).** Filmed frame by frame on the body, the old overhand blow landed from
  a hand at belly height with the stick sloping 29 degrees *up* into the head - a spear thrust from below - then swept
  on down through the man it hit and stood bowed over him (26 degrees of lean, 16 of spine bend, head down, free arm
  hanging) frozen for 0.16 s. In this grip (wrist snapped, forearm turned) the stick runs on nearly along the forearm,
  so the arm's height sets the stick's: the blow now lands with the arm out at shoulder height and the stick near level
  on the side of the head, the man upright and his free hand in at his chest; it carries on down and across his own
  body to the left, clear of the man he hit, and goes straight back to the ready position.
- **Spacing.** A swung stick is spaced like a punch: through the wind-up he steps in (or back) so its outer third lands
  - about 1.8 m between the two men with a lathi, 1.6 m with a pipe (`Fighter.WeaponContactDist`). It used to lunge at a
  fixed 1.8 m/s whatever the distance, so it landed at whatever range he happened to be.
- **The pipe's flat swing is flat.** It stood the pipe straight up as the blow began and landed it as a rising
  diagonal. Its keys now come from a search over the arm's whole range (the local solver stuck 17-28 degrees off): the
  pipe trails level beside the right shoulder, comes round level onto the head and wraps round to the left, the
  forearm rolling from palm-down to palm-up as in a forehand.
- **Speeds at the hit, now:** lathi 24 m/s, pipe 18 m/s, overhead smash 31 m/s, each peaking within 15 ms of contact.
- **Flat swing (pipe), overhead smash.** Solved the same way: the pipe from back past the right shoulder, across at
  head height to the left; the smash from above and behind the head, down onto the head and on toward the floor.
- **Solid.** A held stick is turned about the grip until it rests on what it meets (its own man, another man, a crate,
  a wall, the floor); it never keeps a turn that makes it worse, and when it is pinned it takes the smallest turn of
  the wrist that frees it. Live match: at most 4 cm into anything after clearing (often a thigh's fitted shape, which is
  larger than the skin).

### Walking and running

Steps follow the measured relation between speed and stride: walking people keep step length / cadence (the "walk
ratio") almost constant, so a slow walk is shorter steps, not slow-motion ones (slow 0.59 m at 96 steps/min,
preferred 0.71 m at 112, fast 0.84 m at 126); running is ~160-175 steps/min; fighting footwork is short quick steps.
Both feet take turns: the gait lab (`--lab --gait`) films one man walking and running at each speed and logs every
foot's height and speed (`LB_GAIT=1`); in a live match no foot stays up longer than about a second (it was up to
13 s - men travelling on one leg - from a blending bug, now fixed). Standing still, Vicky (arms crossed) has both feet
down 99.7 % of the time; the rest of a standing man's raised-foot frames are steps while turning on the spot and the
raised rear heel of a boxing stance.

### Gang stuck at the entry (LastBell_9)

In Behind Block C the school door's walk-in path ran straight into the tap stand just outside the yard, so men stood
"entering" at the door for the whole fight (200-270 s in bot runs). The door's path now clears the stand, and any man
held up on his way in steps sideways after 0.4 s and, after 1.5 s, walks through what blocks him until he is in the
yard. All five arenas were run with the bot: no man takes longer than a normal 4-6 s walk-in.

### Slow-motion camera (LastBell_9)

The defence, counter and focus-strike shots are composed by `Game/ShotDirector.cs` instead of being placed at a fixed
offset (the fixed shots were rendered frame by frame from a bot fight and filmed men from behind, through crates and
over bystanders' shoulders). When a shot starts it scores about 200 camera positions round the two fighters for:
a clear line of sight to Arjun's head and body and to his opponent (no other man, no crate, no attacker's arm across
his face); nobody standing and no crate in the foreground; Arjun seen from the front or three-quarters; the angle the
moment wants (three-quarter front for the defence, low and side-on for the counter's blow); and staying on the same
side of the line as the previous shot. The lens is set so both men fill the frame. The shot then travels with the pair,
and if someone walks into it a new shot is composed. A counter is filmed on the man it is thrown at.

### Balance, pressure and feel (tuned with the autopilot)

The game's own autopilot bot (`AutoPilot.cs`, "a decent player") was run headless through dozens of seeded fights to
measure the game, then again after each change. Before: it lost every fight on every difficulty, knocked out after
about a minute of a 3-minute fight with 0-3 of 11 men down. After, on Normal: it wins about half its fights, which run
95-276 s, reaching the last 30 seconds, Vicky and the Master.

| | Before | After (Normal) |
|---|---|---|
| Bot wins | 0 of 60+ | 5 of 10 (LastBell_8; 1 of 10 since LastBell_9's harder Normal) |
| Fight length | ~60 s | 95-276 s |
| Arjun's blows that land | 45-55% | 53-81% (most fights 68-77%) |
| Counters that land | ~50% | 127 of 135 |
| Slow motion, outside the focus strike | up to 62% of the fight | about 30% |

- **Difficulty** (`Game.EnemyDamage`, `HeroDamage`, `EnemyHP`; `LB_BALANCE=enemyDamage,heroDamage,enemyHP` overrides
  them for tuning runs; `MaxTokens` and `Aggression`, with `LB_AGGR=tokens,aggression` to override). Raised in
  LastBell_9 because the game played too easy:

  | | Gang damage | Arjun's damage | Gang health | Men attacking at once | Aggression | Bot wins (10 fights) |
  |---|---|---|---|---|---|---|
  | Easy | 0.30 (was 0.22) | 1.90 (2.05) | 0.80 (0.75) | 2 (1) | 1.05 (0.8) | about 9 of 10 |
  | Normal | 0.34 (0.30) | 1.72 (1.85) | 0.88 (0.80) | 3 (2) | 1.15 (1.0) | 1 of 10 (was 6), most reach Vicky |
  | Hard | 0.40 (0.36) | 1.60 (1.75) | 0.95 (0.85) | 3 | 1.35 (1.25) | 0 of 10, 3-7 of 11 men down |

  The bot is weaker than a good human player, so Normal is set where it nearly always reaches Vicky but rarely beats
  her: a player has to defend and counter well to win. (The escalation still adds a man when the gang is down to its
  last three, in the last 45 seconds and in a lull.)
- **Blows land when they should.** No lock-on to a man falling or getting up; a combo moves on to the next man when
  the one it was on goes down; Arjun steps in up to 1.5 m and keeps tracking a man who moves during the blow; his blows
  get a hand's width more room. A small chevron marks the man the next blow will go to.
- **The counter is protected.** Through its wind-up and landing, the others' blows hurt but do not stop it (they cut
  it off in 6 of 17 counters before).
- **Stamina.** Jab 3, cross 5, hook 7, uppercut 10 (were 5 / 7 / 9 / 12); stamina comes back in a blow's recovery
  and sooner after spending. Winded, Arjun gasps, the bar and "WINDED - BREATHE" pulse and the screen's edges grey.
- **Pressure rises.** One more man may attack at once when the gang is down to its last three or in the last 45
  seconds, and another when nobody has thrown anything for 3 seconds; the gang's aggression climbs with the clock.
- **The lathi-wala tells his blow:** a grunt and the stick's whoosh as he lifts it, and a 0.46 s wind-up (was 0.40).
- **Slow motion stays special.** After a slow-motion shot ends, the next 5 real seconds get a quick dip and an impact
  freeze instead of another full shot; a full-length counter needs a knockdown or 12 s since the last; a focus chain
  ends after 2.5 s; the focus meter refills from the blow's own damage (not the difficulty-scaled one).

### Performance and graphics settings

- **Limb collision solver** (keeping arms and legs out of other bodies, 85% of the game logic's time): warm-started
  from last frame's correction, no allocations per search step, a per-frame budget of 160 skeleton checks, and a
  second pass only for men with someone within reach. Timed on identical game states: mean cost down 35-38%, the
  99th-percentile spike halved (21-26 ms to 12-13 ms a frame on a slow 2-core test machine).
  `LB_SOLVER_OLD=1` restores the old solver for comparison, `LB_EVAL_BUDGET` sets the budget.
- **SETTINGS** (title and pause menus; saved to `lastbell_settings.txt`): quality preset (Low / Medium / High /
  Ultra), shadows (off / 1024 / 2048 / 4096), render scale (50-100%: the 3D scene is drawn smaller and scaled up, the
  HUD stays sharp), anti-aliasing (on restart), frame cap, VSync, fullscreen. On first run the game tunes itself: if
  a fight runs below 45 fps it steps the preset down and says so, until it is smooth or at Low.

### Upright walking, sprinting away

- **No tilt when walking.** The body leaned into turns by how fast the *body* turned (up to 20 degrees sideways), so
  turning on the spot or swinging the camera round tipped a walking man over. It now leans by how fast the *path*
  curves, by the physics of it (tan = v w / g), and only partly at walking pace: at most 2.5 degrees walking, 7 running,
  12 sprinting. The lean into a start or a stop is 3.5 degrees at most walking (it was 14 at any speed). The ankle
  strategy (turning the whole body about the ankles to keep the weight over the feet) is for standing only: checked on
  the frames both feet were down, it rocked a walking body back and forth at every step. Guarded footwork keeps the trunk
  over the feet (2-3 degrees, was up to 8); a hurt Arjun stoops but no longer lists sideways.
- **Sprint near the gang.** In a fight he faces the nearest man, so Shift to run *away* blended the run 80 % toward where
  he faced - straight into the gang - and then braked him to 15 % speed as a "sharp reversal" while the body turned at
  4.8 rad/s. A sprint now starts with a pivot (up to 16 rad/s from a standstill) and drives off the way the stick points,
  with a quicker first step; it carves arcs only once at speed. It no longer needs 12 stamina (a fight seldom leaves
  that, so Shift often did nothing): it works whenever there is any stamina, slower when winded, drains 6/s and stops the
  regeneration while it lasts. A sprint ends when he does anything else, so it can't keep him out of his guard.

### Bodies on the floor

A man knocked out on his back held his hands 0.4-0.6 m up in the air and his heels 10-18 cm off the floor: the lying
pose had the shoulders and elbows flexed and the hips bent. The poses are now solved on the body for floor contact
(every build): palms and fingers within 1 cm of the floor, heels on it, the back of the head resting; groggy, one knee
drawn up with the heel down. Face down was already right. Bodies lying on the floor are also held by friction almost
completely (mobility 0.015, was 0.08): men walking into one are moved off it instead of sliding it across the floor.

### Smooth movement

When one movement gives way to another (guard to punch, punch to being hit, hit to stagger), or the pose source
changes inside a movement (a captured clip taking over joints the procedural pose held), the body eases from the pose
it actually had into the new one over ~0.2 s (0.15 s when hit, staggering or dodging) - the joint angles and the
captured-clip rotations with the same weight, so the blend never leaves the range between the two poses. Outside a
hand-over a movement plays exactly as made (a walk or run is never filtered). An earlier version carried the old
movement's velocity into the new one; a frame where the pose source switched became a huge 'velocity' and flung
elbows up to 600 degrees backwards - removed.

### Feet stay planted: real steps

A foot on the floor stays where it was put. It doesn't slide while the body moves over it, turns on it or is pushed.
It moves only by stepping: it is lifted, carried in an arc and put down. (`Fighters/FootPlant.cs`; `LB_NOPLANT=1`
turns this off.)

- **Planted.**
  - **The contact point.** The point that touched the floor (heel, ball or toe) is held there. The leg is solved for
    it (two-bone IK about the hip, the knee bending in its own plane).
  - **The foot.** It keeps its animated pitch and roll, so a heel can lift and the foot rolls over the ball, but it
    doesn't turn about the vertical.
  - **Limits.** The ankle has its range (about 50 degrees). No part of the sole goes below the floor; a lower point
    becomes the new contact.
  - **Hovering feet.** A stance that left a foot hovering a few cm above the floor now has it standing on the floor.
- **Steps.** A foot is stepped when the animation wants it more than a step away, when the leg would have to stretch
  past straight, or when the body has turned ~35 degrees over it.
  - **The arc.** The foot leaves the toes, travels in an arc and lands heel first, where its place will be when it
    lands, a little ahead in the direction of travel.
  - **Order.** One foot at a time. Steps alternate: the foot on the side of travel first, then the other restoring
    the stance (the boxer's step-and-drag).
  - **Pushed.** A man pushed by a blow steps (stumbles) instead of sliding.
- **Guarded footwork** is stepped this way entirely. The leg cycle is left out of the pose; only the body's carriage
  (lean, dip) comes from the gait.
- **Walking and running freely** keep the captured walk and the procedural run.
  - **The legs.** A foot the animation puts down is planted, and one it lifts follows the animation.
  - **The stride.** It was re-calibrated from measurements of the animated standing foot (`LB_CALIBRATE=1`). Slow
    walking takes shorter steps instead of the captured brisk step in slow motion.
- **Measured** (`LB_MOTION=file.csv` writes every bone of every fighter per frame; a planted foot is a sole within
  6 mm of the floor for 5+ frames):
  - **Planted feet sliding faster than 0.3 m/s, before:** 91-100% of guarded-footwork frames, 62-97% walking and
    86-96% running. A standing foot slid backward at up to 1.4 m/s while the body went forward: the leg cycle ran
    1.2-2.7 times faster than the ground went by.
  - **Gait lab, after:** footwork 0-6%, walking 6-10%, jogging and running still 25-49%. A run has no moment with both
    feet off the floor yet, so that is the next thing to fix.
  - **Live match:** the median foot speed while planted is now 0.00 m/s in every state, where before it ranged from
    0.1 to 1.7 m/s. The share of planted frames sliding faster than 0.3 m/s went from 34-95% (walking about in a
    fight 77-86%) to 6-38%; what remains happens where a step hands over to a plant.

### Elbows and knees are hinges

Whatever drives them (a capture, the procedural pose on top of it, a blend, the limb collision solver), elbows and
knees are held to their anatomical range when drawn: elbow 0-160 degrees of flexion (at most 5 past straight), knee
0-160 (no hyperextension); a bend stacked past full flexion stops at full flexion instead of wrapping round. Live
match (75 s), with the logging in `--record` runs: 0 frames with an elbow or knee bent backwards before the limit.

### Tension: what a real fight does to you

Arjun has a heart rate. It follows the threat around him (how many of the gang are close, whether one is swinging
at him), every blow he takes (a jolt), how hurt and how winded he is, and the clock. It rises within a couple of
seconds and comes down slowly. What it does follows the stress heart-rate scale used in police and military
training (Siddle and Grossman): fine motor skills go from ~115 bpm, complex ones from ~145; above ~175 vision narrows
(tunnel vision), depth perception goes and hearing shuts out (auditory exclusion).

- **Heartbeat.** Heard from ~115 bpm, beating at his real rate, louder as it climbs.
- **Breathing.** His guard rises and falls with his breathing, faster and deeper as the fight goes on.
- **Tunnel vision.** From ~160 bpm the edges of the screen darken and close in, pulsing with each beat; badly hurt,
  a dull red seeps in. (It replaces the old red screen at low health.)
- **Auditory exclusion.** From ~175 bpm every sound but his heart fades back.
- **Impacts.** The freeze-frame and the shake on each blow grow with its momentum (a jab ~17 N·s, a kick ~150 N·s).
- **Evasion.** Dodge is a fighter's slip or step off the line - knees dip, head and trunk move off the line, feet
  stay under him, still facing the threat - not a gymnastic roll.
- **Camera.** When a body comes between Arjun and the camera, the camera moves in front of it instead of ending up
  inside it.

In a bot match the heart rate went 95 bpm at the start, 121 after the first exchanges, 140, 168, 183 as he was
hurt and winded, and 200 as he went down.

### Defences and counters

Press dodge and Arjun answers the blow that is coming the way a fighter would, picked from what it is (and the
stick, if you push one):

| Defence | Against | What he does | Counter (press an attack as he comes out of it) |
|---|---|---|---|
| Slip left / right | straight punches, the elbow | head just off the line, to the outside of the punching hand | left: lead uppercut, right: right hook |
| Duck | hooks, swings, a swung weapon | knees bend (not the waist), head drops ~30 cm, chin tucked | uppercut, driven up out of the crouch |
| Pull back | a straight punch, with the stick held back | weight onto the back foot, head out of reach | cross, off the back foot |
| Step back | kicks | out of range, the kick falls short | front kick |
| Side-step | kicks (with a side push), charges, the overhand stick, the flip kick | steps off the line at 45 degrees | hook from the angle |

A counter grows out of the defence it follows (the uppercut drives up from the duck), lands on a man still
committed to his miss for 35 % more, and shows COUNTER. With no blow coming, dodge is a slip (side) or pull back.

**Guard and defences, solved on the body.** Arjun's stance, each defence at its deepest point and the body block
are arm angles solved on the skeleton for where the fists and elbows must be relative to the chin, with the
skinned-mesh penetration test (`PenCheck`) in the cost (`Anim.TightGuardArms`, `DefenceArms`, `BodyBlockArms`):

| | Before | After |
|---|---|---|
| Stance: lead fist | 38 cm out, 5 cm under the chin | 29 cm out, level with the chin |
| Stance: lead elbow | 16 cm outside the shoulder line (flared) | 3 cm inside it, over the ribs |
| Stance: rear fist | 9 cm under the chin | on the cheek, 4 cm under the chin |
| Slip right / side-steps | both fists dropped 11-13 cm under the chin | fists level with the chin, 17-23 cm in front |
| Duck | lead fist 35 cm out from the face | 20 cm, both hands by the face |

The hands keep time with the head and body they protect, so no finger passes into the face on the way: through the
whole of every defence nothing goes past the skin allowance, except the pull back, by 1 mm. The defences also move like
defences: in fast (the body is out of the way before the blow arrives), held while it passes, out loaded for the
counter. Before, a plain sine took half the defence to get there and never held, which read as a slow sway.

The block answers what is coming, as a reflex (~70 ms, and the guard goes up in 0.1 s instead of 0.22): the high
guard for a head shot; for a body shot or a kick the elbows drop 11 cm onto the ribs and he crouches a little over
them; for an overhead stick both forearms go up over the head. A parry (block pressed just before the blow lands)
throws the attacker off balance and opens a slow-motion counter, as a defence does.

**The block and the cover.** Blocking is a boxer's high guard: fists at the temples and cheekbones, forearms upright
and side by side in front of the face, elbows down and in, covering the ribs. The cover a man throws up when hit in the
head is the same guard, with the side the blow came from a little higher and further out. Against an overhead stick,
both forearms go up upright in front of the face with the hands open above the head. The arm angles were solved on
the body for where the fists and elbows must be (`GUARD_SOLVE=1`; `GUARD_TEST=1` renders the guards from four sides).
Before, the upper arms were driven across the body, so the elbows met in the middle and the fists ended up out wide
above the head: a V, not a guard.

**Slow motion and camera.** Every defence against a real blow plays in slow motion (0.26x, 0.16x while the blow is passing him). A real blow means an
attacker - the gang, Vicky or the Master - winding up or landing a strike aimed at Arjun, within its reach (a rush or a
flying kick counts from further away). A dodge pressed a moment *before* the blow is thrown also counts: if a blow comes
at him in the first 60% of the dodge, the slow motion and the counter follow. A dodge into empty air, or after the blow
has passed, stays at normal speed. Before this fix the Master's blows never triggered it, and nor did long rushes. The camera cuts to a
held shot chosen so that defence can be seen - and stays still while the blow passes (a moving camera reads as the
camera moving, not the body):

| Defence | Shot |
|---|---|
| Slip | 45 degrees off the punch line behind the attacker, on the side the head moves to: the head comes off the line into clear view and the fist goes past it |
| Duck | low and side-on: the hook or swing passes over the head |
| Pull back, step back | side-on at chest height: the gap opens up |
| Side-step | from above and behind the attacker: he steps off the line |

The camera keeps out of walls and crates and comes in closer if someone walks into the shot. When the counter starts
it eases round to side-on to show it land (see "Slow motion" below). `Game.DodgeSlowMo` turns it off.
The dodge lab films each one: `--autotest 0 80 out/ --lab --dodges --record out/dodges.mp4`.

No jump: fighters do not jump over punches or kicks, only over a low sweep, and none of the gang has one yet (the
Roll_Kicking capture is a high cartwheel kick). Give me a captured leg sweep and a jump defence can answer it.

**Counter: punch or kick.** In the counter window, the button decides. Punch: off a slip the uppercut or hook, off a
duck the uppercut, off a pull back, a step back or a parry the straight right. Kick: off a slip, a duck or a side-step
he is beside the man with the ribs open, so the roundhouse to the body; off a pull back, a step back or a parry there
is room, so the push kick drives him off. Kicks get the same slow-motion shot, impact freeze and hold as punches.
(Before, the counter was punches only, whatever was pressed, except a push kick after a step back even on a punch.)

### Slow motion: when, how slow, for how long

Slow motion is the game's signature, so it is kept for the moments that earn it and timed like a cut in a film.
Every request (a defence, a counter, a parry, a focus strike, a knockout beat) goes through one clock
(`Game.UpdateTime`): the slowest request wins, it eases *down* fast (~45 ms, a beat) and back *up* slowly (~0.6 s,
a breath). Before, four systems wrote the clock directly and overrode one another, so speeds snapped 0.25 -> 0.4 -> 1.

**Budgeted (measured with the autopilot).** With every counter at full length the fight ran in slow motion 38-62% of
the time, which stops it feeling special. Now the full treatment (the long hold, the drifting camera) is kept for a
counter that drops the man or the first in 8 real seconds; others get a short, punchy version (0.12 s hold, back up in
0.3 s). A counter's wind-up runs at 0.55x and only its last 0.06 s into contact deep (0.15x): the captured blows wind
up for 0.26-0.5 s, and slowing a fixed share of that had counters taking 1.3-2.6 s of real time from the press to the
hit. A counter that misses releases at once instead of holding through the rest of the blow. Counter slow motion went
from 12-19 s to 2-7 s per fight.

| Moment | Speed | Held |
|---|---|---|
| A defence against a real blow | 0.26x; 0.16x while the blow is actually passing him (the near miss) | through the defence |
| The counter window after it | 0.3x, with a "STRIKE - COUNTER" cue | up to 1.4 s real time |
| The counter's wind-up | 0.55x | |
| The last 0.06 s into contact | 0.15x: the blow is seen arriving | |
| Contact | a freeze (0.11 s, 0.16 s on a knockdown), a lens punch-in, a heavier impact | |
| The reaction (full) | 0.1x for 0.32 s (0.5 s if he goes down), then easing to 0.45x | 1.25 s after the hit (1.9 s on a knockdown) |
| The reaction (short: not a knockdown, within 8 s of the last full one) | 0.1x for 0.12 s, back to 0.7x in 0.3 s | 0.5 s |
| Parry (block just before a hit lands) | the same counter window and shot as a defence; the counter is a cross | |
| Focus strike | 0.2x through the strike, 0.08x for 0.3 s as it lands, easing out over 0.7 s | 1 s after the hit |
| The last of the gang goes down | 0.22x for 1.1 s | |

The counter used to play at 0.4x and the shot ended 0.15 s (game time) after the blow's active frames - about
0.9 s in all, cut before the camera's 0.8 s move to side-on had finished. Now the camera is in place in 0.45 s, before
the blow lands, and after the hit it drifts slowly round the two of them.

### Where a blow lands, and the splash

The ripple and the spray of drops from a blow used to go to a fixed spot 18 cm in front of the head or chest
centre, wherever the fist, foot or stick really was: on average 31 cm off (up to 1.4 m for a stomp). They now go
on the skin, or the blocking forearm, that the striking surface actually touches - the knuckles, the instep, the
elbow or the part of the stick nearest him, found on the body's solid shapes as drawn - lifted 2 cm off it so the
ripple is not half buried. The striking surface is within 5-15 cm of the skin at that moment (one frame of a fast
blow). The drops leave the way a blunt impact throws liquid off a surface: out along the skin's normal, fanned round
it, carrying some of the blow's sideways sweep (Comiskey, Yarin & Attinger 2017, on back spatter of blunt impacts).
Before, they flew along the blow into the body, where the skin hid half of them. `LB_IMPACT=1` (with `--autotest`)
logs each blow's landing point against the old spot.

A swung stick now lands when the stick, as drawn, reaches the body (its frame taken from the hand bone, not the
last drawn matrix, which was a different space and put the hit 5-9 m away). A stick that never gets within 22 cm of
him in the blow's window is a miss, not a hit from half a metre away.

### Arms folded, clapping, and limbs kept out of the body

Folded arms are how people really hold them: the upper arms brought forward so the forearms lie across the lower
chest in front of it, stacked - the left underneath with its hand tucked under the right upper arm, the right over
it with its hand round the outside of the left upper arm. Before, the forearms crossed in an X out in front with
flat open hands sticking out past the sides. The clapping taunt turned the shoulders so far that the hands passed
each other, forearm through forearm, and never came apart: the palms now meet at the midline and open about 22 cm.

Every held pose is checked on the real skinned mesh, clothes included (`PEN_TEST=1`, `Design/PenCheck.cs`): any
vertex of an arm that lies under the surface of the trunk, the head or the other arm. Against the clothed trunk or a
sleeve, 2 cm is allowed (two layers of cloth - the kit's top stands 6.5 mm off the skin - and the flesh under them
squash where an arm presses); against the bare head, 1 cm. `PEN_FIX=<pose>` finds the least change of the arm angles
that clears it. That took the block's thumbs out of the temples (3 cm in), the brawler guard's lead elbow out of the
ribs (3 cm), the pointing taunt's hand out of the belly and the clap's forearms out of each other. Of 52 pose and
build pairs, all are within those allowances except the folded arms, where 2.4-4.2 cm remain at the squeeze points
hidden under the arms (the tucked hand, the inner forearm against the ribs, the upper arm against the chest fold).

### Captured motion from the CMU database: running, the guard, getting up

Motion capture from the CMU Graphics Lab database (mocap.cs.cmu.edu, free for research and commercial use; BVH
release by B. Hahne) now drives the movements that looked least human. `tools/blender/cmu_clips.py` cuts, turns,
resamples and loops the captures; `convert_clips.py` retargets them like the Mixamo clips; `merge_clips.py` adds
them to `assets/clips.lbc`. "The data used in this project was obtained from mocap.cs.cmu.edu. The database was
created with funding from NSF EIA-0196217."

- **Running.** Three captured strides (jog 2.8 m/s, run 3.4, faster run 4.1; 153-176 steps/min) blended by speed and
  locked to the stride phase. Faster or slower than any capture, the legs' and arms' swing is scaled about its centre
  by the stride wanted over the captured one. The body is set on the floor where the stance foot is lowest instead of
  being pulled down onto the lower foot every frame, which had kept one foot on the floor all the time. Gait lab:
  airborne 0% before -> 44% at 3-4 m/s and 55% at 4-5.5 m/s, foot contact 0.13-0.17 s (was 0.33 s). At 5 m/s the
  run was a crouched shuffle; it is now upright with knee drive. Subject 127's crouched obstacle-course runs and
  subjects 141/143 (wrong frame rate in the files: 343 steps/min) were measured and rejected.
- **The guard stance.** The guard stood in the first frame of a captured punch: ankles 0.69 m apart, hips 13 cm down,
  a squat. It now uses the average stance of a boxer's guard (CMU 14_01, mirrored to lead with the left foot, turned
  to face like the punch capture): ankles 0.48-0.52 m apart, hips 5 cm down (CMU boxers: 0.4-0.6 m, 2-5 cm).
  Punches are thrown off that stance instead of jumping into the wide straddle (ankles 0.62 -> 0.57 m in a punch).
- **Getting up.** From the back (CMU 140_08: sits up, rolls onto a hand and knee, stands) and from face down
  (139_16: hands and knees, a foot forward, stands), eased in from however the body came to lie, at 1.75x and 1.15x
  (3.3 s and 3.0 s), with the captured hips' travel and its last turn carried into the facing. Before, two hand-made
  key poses were blended into a crouch-to-stand clip.

### Shaking legs (fixed)

The legs shook because of the foot-planting system, not the animation: with planting off, the knees' and hips'
frame-to-frame wobble (the angle minus its 5-frame running mean) fell to zero. Three causes, each seen frame by
frame in the hit lab:

- **Re-stepping while standing.** A standing man re-set a foot whenever it had drifted 9 cm from where the pose
  wanted it (as he turned to face someone), and "tidied" his stance at 6 cm: his feet shuffled every 0.3-0.5 s. Now
  10-15 cm of twist and sway over planted feet is allowed before a foot moves (16 cm standing, at most one re-step
  per 0.6 s, tidying at 11 cm after 1.2 s).
- **One-frame flicks.** When a step started or landed, or the foot rolled onto another contact point, the leg's IK
  solution jumped in one frame. The legs' joints now follow a change of plan over ~25 ms.
- **Blows fighting the feet.** The captured punches and kicks bring their own footwork (step-in, pivot on the ball);
  the feet were pinned and re-stepped against it. During a captured blow the feet now follow the capture.
- Also removed: a "shuffle in place" that the new gang AI did while picking its moment (a velocity that flipped back
  and forth 1.4 times a second, so the feet kept stepping).

Measured, share of 1 s windows with more than 1.5 degrees of leg wobble: hit lab, a thug standing 33% -> 0%, Arjun
18% -> 14% (he is being hit throughout). Live match, during blows: Arjun 74% -> 53%, thugs 56% -> 39%, the Pehlwan
100% -> 11%. Walking and stepped footwork keep the wobble of real stepping (the same as with planting off).

### Leg stabiliser: no shudder

Even after the fixes above, a leg could still flick one way and straight back between frames wherever two of the
things that steer it disagreed (blends between movements, reaction springs, the planted-foot IK, the limb collision
solver, the floor) - with planting and the collision solver both switched off, 223 such shudders remained in a
minute of fighting, so there was no single cause to remove. Real joints cannot do it: a limb's direction of turn
reverses only through slowing down. So the joint rotations actually drawn now pass a stabiliser
(`JointFilter`, `Fighters/Rig.cs`): a hip, knee or ankle that turns round fast (over 20 deg/s both ways) for the
second time within 80 ms - back, forth, back - moves only slowly (12 deg/s) in the new direction until the old turn
has died away (~40 ms). One fast turn-round (a knee at heel strike, a kick's leg coming back) is movement and
passes untouched, so walking, running and kicks are unchanged (gait lab: same contact times, flight and slip).

Measured on the bones as drawn (`MotionLog` now records exactly what was on screen, with the body's scale taken
out of the rotation - the scaled Pehlwan and chain-snatcher had read as shaking from that alone): leg joints
reversing twice in a row at more than 1 deg per frame, one minute of fighting: 387 -> 0; hit lab 49 -> 0; gait
lab 0. Below that (0.5-1 deg per frame, 15-30 deg/s) 13 remain in a minute, too small to see.
(`scratch` audit: zigzag.py; `LB_FILTERLOG=1` lists any reversal the stabiliser lets through.)

### The Pehlwan's leg (stepping on the spot)

The big man's leg kept shuddering after the stabiliser because it was not a flicker but a loop: standing still,
his rear foot stepped every 0.3 s for ever. His own stance had his legs nearly straight (98% of their length), so
the rear leg was "at full stretch"; the step that was meant to fix it landed it stretched again (3 cm past what the
leg reached), which asked for another step. Now (1) a foot that stepped because of a stretch and lands stretched
again is left where it is - its heel may lift - until the body moves or the stance changes, and (2) he stands in
the same captured, soft-kneed fighting stance as the rest of the gang. Hit lab: his idle steps 1 every 0.3 s -> 1
on arrival; live match, his legs' wobble moving about 3.0-3.3 -> 0.5 deg RMS, in blows 2.6 -> 0.15.

### Eyes on the opponent

A fighter's trunk is side-on in his stance and turns as he circles and throws, but his head keeps facing the man he
fights: the head is turned (up to 60 degrees) toward him with a short lag. Head off the opponent, median, in a match:
circling gang members 40 -> 1.5-6 degrees, standing 8-37 -> 1-8.

### The gang: not a merry-go-round

Most people in a fight are held back by tension and fear and hit those who are weak or not looking (Collins 2008,
*Violence: a micro-sociological theory*). Each gang member now has his own nerve: the nervous keep further off and
wait for an opening (Arjun busy, hurt or turned away), the big men press. Circling comes in fits - steps, a pause,
probing in toward reach and back out - and they give ground when Arjun comes at them. Squared up, a man stops at the
edge of reach and picks his moment before he commits (into an opening he goes straight in), may lose his nerve and
back off, and after a blow he steps back out of reach. Match (60-75 s): standing 11% -> 13-20% of the time, speed
variation within a second 0.49 -> 0.56-0.64, spacing 10-90% 1.4-4.2 m -> 1.3-3.7 m.

The dodge camera also no longer films the side of a crate: a crate between the camera and the fighters brings the
camera in front of it (a 1.5 s shot of cardboard was found in a recorded match).

Not done: punches and kicks keep their Mixamo captures (only the legs changed); the CMU guard's footwork
(the boxer shuffles 15-20 cm a second) is not used, only its stance; a man getting up in a crowd still has his limbs
pushed about by the bodies around him (joint spikes in 0.3% of get-up frames).

### After the fight

When Arjun loses, the gang gloats the way people do: hands on hips laughing, arms folded looking down at him, a slow
clap, or pointing down and laughing. Each gang member has his own.

### Grounded combat

- **Balance.** Every hit drains it. When it runs out, the fighter topples: onto his back if the blow came from the front, face-down if it came from behind. Big hits cause a stumbling stagger instead of a canned animation.
- **Where it lands matters.** Head shots snap the head away from the blow (back for straight shots, sideways for blows from the side, up for blows from below), body shots double the fighter over (motion captured), and leg shots buckle the stance. The size of the reaction comes from the blow's momentum.
- **Momentum.** A push kick drives a thug back a stride, and if he hits a wall, a rack, a tank or a crate, he takes extra damage. Breakable props smash.
- **Stamina.** Punches, kicks and rolls cost stamina. When you're winded, your guard drops and you hit slower and weaker.
- **Injury.** As health drops, fighters slow down and start to hunch.
- **Blocking and counters.** Blocking costs stamina, and a guard break staggers you. Block just as a hit lands to parry it: the attacker is thrown off balance and a slow-motion counter opens (strike to take it).

### Movement (GTA / Max Payne style)

- **Momentum.** Characters speed up and slow down, and a sharp reversal at speed plants the feet first.
- **Turning.** Out of a fight, the body turns at a limited rate and the run follows it, so changes of direction carve arcs.
- **Gaits.** Walk, jog and sprint each have their own stride, synced to the distance actually covered so the feet don't skate.
- **Body motion.** Hips and shoulders counter-rotate, arm swing grows with speed, and the body bobs: high at mid-stance when walking, high in the flight phase when running.
- **Weight.** Bodies lean into acceleration and into curves, and lean back when braking: a little when walking, more running, most sprinting (see "Upright walking").
- **Two stances.** Out of a fight, Arjun walks relaxed with his weight shifting and his gaze wandering. Near enemies, the guard comes up and he uses boxer footwork, stepping in any direction while facing his opponent.
- **Turning in place** uses small steps instead of spinning on frozen feet.
- **Footsteps** are audible, and sprinting is louder.

### Focus strike (slow motion)

- **How it works.** Hold **Q** and attack: time slows to a crawl and the camera swings in close, beside the punching arm, framing Arjun's fist and the target's face.
- **The blow.** It lands harder (1.35x), with a heavier impact and lowered, slowed sound. Time drops further (0.08x) for a beat as it lands, then breathes back out to full speed.
- **Chaining.** Keep Q held to chain several blows in the same slow motion.
- **The Focus meter** (gold bar) pays for each strike. Landed hits refill it, and it also recovers slowly on its own.

### Reactive third-person camera

The camera follows the fight the way a camera operator would (`Game/CameraRig.cs`):

- **Moves like a dolly, not a rod.** Position, aim, distance and lens follow critically damped springs, so every
  move eases in and out. The dolly has a top speed of 5.5 m/s.
- **Frames the group.** In a fight it fits Arjun, the man he faces and anyone else closing in (within 3.5 m), pulling
  out or coming in to keep them in frame. It uses a slightly longer lens (46 degrees), which compresses the space
  between the fighters. Out of a fight it gives lead room ahead of where Arjun runs.
- **Rule of thirds.** Arjun is over-the-shoulder on one third of the frame, his opponent on the other.
- **The 180-degree rule.** The camera keeps to one side of the line between Arjun and his opponent. Left alone, it
  drifts slowly round to a three-quarter view across that line and never crosses it. You can always turn it; it waits
  1.2 s after you let go.
- **Someone in the way.** It swings round them, up to 45 degrees, on its own side of the line. It comes in front of
  them only if every angle is blocked, and only if they stay in the way (a man crossing the shot is let pass).
- **Props.** It cranes up over a low crate or barrel and comes in front of a tall one. It never films through a prop
  or sits inside one.
- **Handheld feel.** A slow drift, as a held camera breathes, larger as Arjun's heart races.
- **Impacts.** Punches sway it, landed blows push it in, and hits Arjun takes jolt it away from the blow. These are
  smaller now (roll at most 6 degrees, field of view at most 9). A heavy blow rocks it at 2-3 Hz, settling over half a
  second, instead of a 7 Hz rattle.
- **Knockouts.** Knocking a man out gives a short beat: a push-in and a moment at half speed.
- **Measured** (`LB_MOTION` also writes the camera path): a 60 s live match against the previous camera, outside the
  intended dodge cuts.
  - **Aim:** turns at 77 degrees/s at the 95th percentile, down from 174.
  - **Movement:** 5.6 m/s at the 95th percentile, down from 13.0, and 24 m/s² of acceleration, down from 175.
  - **Jumps:** frames moving faster than 12 m/s went from 114 a minute to none.

### The five arenas

| Arena | Setting | Prop mechanics |
|---|---|---|
| **Godown No. 7** | Warehouse, night | Kick oil drums to bowl over thugs; racks, forklift and pallets to slam into; crates hold planks and snacks; steel pipes |
| **Behind Block C** | School backyard at sunset | Smash the old desk pile for plastic chairs; cricket bat; bins hide bottles; compound wall |
| **Chor Bazaar Lane** | Night market | Fruit carts spill vada pav; bamboo lathis; bottle crates for throwing; stalls and scooters as walls |
| **Site 14** | Construction site, noon | Endless bricks to throw from the brick piles; cement bags burst into dust; scaffolding, mixer, shovels, rebar |
| **9th Floor Terrace** | Rooftop at night | Three broken gaps in the parapet: knock thugs through them and they're gone; water tanks, AC units, pots |

Weapons wear out and break. Food (vada pav, cutting chai) restores health and stamina.

---

## Project layout

```
src/
  Program.cs            window, entry point, --gallery mode
  Core/                 Gfx (renderer, shadow maps, skin mesh drawing), Shaders (GLSL), Fx, Sfx (synth audio), Input, Util
  Fighters/
    Skin.cs             loads the sculpted character kit, assembles each character from its parts and skins it
                        (linear-blend skinning on the CPU, split across cores); procedural fallback skin
    Rig.cs              47-bone skeleton: spine, neck, head, arms, 3-joint fingers and thumbs, legs, feet
    Anim.cs             poses: stances, locomotion, attacks, reactions, falls (procedural + motion capture layered)
    Clips.cs            motion-capture clips: loader, sampling, attack-to-clip table, measured contact and momentum
    FighterPhysics.cs   reaching the target, momentum of blows, friction, the pendulum fall
    Defence.cs          the defences (slip, duck, pull back, step back, side-step) and their counters
    Stress.cs           heart rate under threat: heartbeat, breathing, tunnel vision, auditory exclusion
    RigHeld.cs          solid bodies: body capsules, held weapons and fists / feet kept out of bodies and the floor
    Fighter.cs          shared physics, balance, damage, reaction springs
    Player.cs           Arjun
    Enemy.cs            gang types and Vicky's AI
    Master.cs           the Master's AI
    Moves.cs, Looks.cs  frame data and character designs
  World/                Arena, Prop, PropArt, Items, Arenas (the five locations)
  Game/                 Game (flow, clock, spawning), GameWorld (combat, collisions, props, items),
                        GameUI (HUD, menus), CameraRig, Story, Showcase, AutoPilot
assets/body.lbm         the character kit (body + 28 wardrobe parts), built by tools/blender/build_character.py
assets/clips.lbc        15 motion clips retargeted to the game skeleton, built by tools/blender/convert_clips.py
tools/blender/
  base/BaseHuman.blend  realistic base body (A-pose, quad topology, 61-bone rig) - see "Credits and licences"
  build_character.py    Blender (bpy) pipeline that turns the base body into the game kit
  skeleton.json         the game's rest skeleton, exported by the engine
  out/                  lastbell_character.blend / .glb - Rigify-rigged kit for editing in Blender
```

## Characters: the Blender pipeline

Every character is one shared body plus the wardrobe pieces in its `Look` (hair style, beard, glasses,
collar, tie, belt, vest, kurta, shawl, chain, cap, bandana, watch, kada, footwear). Rebuild the kit with:

```bash
dotnet run -c Release -- --export-skeleton tools/blender/skeleton.json      # only if Rig.cs changed
blender -b --disable-autoexec --python tools/blender/build_character.py -- \
    tools/blender/base/BaseHuman.blend tools/blender/skeleton.json assets/body.lbm tools/blender/out
```

What the script does (Blender 4.x, about 10 s):

1. Cleans the base body (removes cornea, teeth and fur cards), reduces it to ~9k vertices while keeping
   the face, neck and hands dense, and converts it to game space.
2. Retargets it bone by bone onto the game skeleton, whose proportions were measured from the base body,
   and converts its skin weights (neck and 3-joint thumbs included).
3. Relaxes the anatomy under clothes (Taubin smoothing), paints clothing zones, adds cavity shading.
4. Fits the wardrobe to the skin: hair and caps are lofted over the skull from a clean hairline; collars,
   belts, cuffs and hems are rings shot from the body's axis; tie, pocket and placket are panels projected
   onto the chest; shoes, sneakers and juttis are lofted around the measured foot with a real sole, heel,
   throat and toe; chappals are a sole and thong straps over the bare foot.
5. Writes `assets/body.lbm` (format LBM2) and a Rigify-rigged `.blend`/`.glb` with every part bound.

Reference checks: the fist follows boxing guidance (fingers rolled into the palm, thumb across the middle
phalanges of the index and middle fingers); footwear follows real construction (sole, heel counter, quarter,
vamp, throat; trainers ~30 mm heel / ~22 mm forefoot; flat-soled jutti with a high back and upturned tip).

## Character kit (rigged, morphable, for any game or animation)

`tools/blender/kit/` builds `CharacterKit`: the man, woman, boy, girl and two 6-year-olds as `.glb` / `.fbx` /
`.blend` with a Mixamo-named humanoid skeleton in a T-pose, ~395 face and body feature blendshapes, 59 facial
expression units plus ready-made expressions and visemes, a Mixamo retarget script and a skeleton re-fit tool. See
`tools/blender/kit/README.md`.

## Sample characters for future use: man, woman, boy, girl, kids

`tools/blender/build_samples.py` builds six rigged, clothed sample models from MakeHuman's CC0 base mesh and
morph targets (shipped in `tools/blender/makehuman/`, only the files that are used):

```bash
blender -b --disable-autoexec --python tools/blender/build_samples.py -- tools/blender/makehuman tools/blender/samples
blender -b --disable-autoexec --python tools/blender/render_samples.py -- tools/blender/samples tools/blender/samples/lineup
```

| sample   | sex    | age | height  | height source                                         |
|----------|--------|-----|---------|-------------------------------------------------------|
| man      | male   | 30  | 164.9cm | NCD-RisC mean adult height, Indian men born 1996      |
| woman    | female | 30  | 152.6cm | NCD-RisC mean adult height, Indian women born 1996    |
| boy      | male   | 14  | 160.6cm | IAP-2015-based Indian growth reference                |
| girl     | female | 12  | 148.7cm | IAP-2015-based Indian growth reference                |
| kid_boy  | male   | 6   | 114.6cm | IAP-2015-based Indian growth reference                |
| kid_girl | female | 6   | 113.3cm | IAP-2015-based Indian growth reference                |

* Age and sex come from MakeHuman's measured macro targets, combined exactly as MakeHuman does (its age slider is
  1-25 years over 0-0.5 and 25-90 years over 0.5-1). Height is reached with MakeHuman's own height morph.
* Female/male proportions are checked against anthropometric data: the women's shoulder/hip breadth ratio is
  ~0.90 of the men's (published means ~1.15 vs ~1.28); the woman is corrected to that with MakeHuman's
  measurement targets, the 12-year-old needs no correction, and the 6-year-olds are left as MakeHuman makes them
  (pre-pubertal skeletons differ little). Waist/hip ratio comes out at 0.61 for the woman and 0.72 for the man.
  `samples/male_female_proportions.png` overlays the height-normalised silhouettes.
* Each model: body, eyes, brows, hair (short, bun or ponytail), top, trousers or knee-length skirt, shoes; a Rigify
  rig whose deform bones carry MakeHuman's own skin weights; `.blend` and `.glb`.

### Mixamo-ready versions

```bash
blender -b --disable-autoexec --python tools/blender/mixamo_export.py -- tools/blender/samples tools/blender/mixamo
```

`tools/blender/mixamo/` holds, per sample, `<name>.fbx` (one unrigged mesh in T-pose, texture embedded - Mixamo's
"embed media" rule) and `<name>_obj.zip` (`.obj` + `.mtl` + texture zipped, for Mixamo's ZIP upload). The rig is
baked out because Mixamo's auto-rigger expects a plain character; vertex colours are baked to a 2048 px texture.
Each file is ~1.3 MB, ~17k faces - well inside Mixamo's upload limits.

## Motion clips

```bash
# 1. sample the Mixamo FBX files (30 fps, "mixamorig" skeleton) into world-space joint rotations
blender -b --disable-autoexec --python tools/blender/extract_clips.py -- tools/blender/mixamo_clips /tmp/clipdata
# 2. retarget onto the game's 17 driven joints and write assets/clips.lbc (+ clips.json with per-clip notes)
python3 tools/blender/convert_clips.py /tmp/clipdata assets/clips.lbc assets/clips.json
```

Retargeting works on world-space rotation deltas from each capture's rest pose, so it does not depend on the source
character's proportions: each game bone gets its rest direction from the Mixamo T-pose, the hips' travel is scaled
to the game's hip height, and walk cycles are made in-place (their stride is reported). To add a clip, drop the FBX
in `tools/blender/mixamo_clips/` (export from Mixamo as FBX, 30 fps, "with skin" or "without skin"), rerun both steps
and map it in `src/Fighters/Clips.cs` (`Clips.Moves` for attacks: the frames where the wind-up starts, the blow
lands and the fighter is back in guard).

`CLIP_TEST=all dotnet run -c Release -- --gallery out/` renders a contact sheet per clip on the game body (front and
side), the game's moves at contact, and the get-up sequence. `--no-clips` runs the game fully procedural, for
comparison. `LB_NO_SOLID=1` turns the solid held weapons off (for before/after pictures). `STICK_TEST=1` renders the lathi stance and overhand blow, and the gang's gloating poses. Autotest
extras: `--vicky` brings Vicky in after 3 s; `LB_FORCE_ATK=VFlip` makes the boss use one move. The autotest saves a
frame at every blow that connects (`contact_*.png`) and logs the measured gap between the striking surface and the
body in `log.txt`.

## Credits and licences

The animations in `tools/blender/mixamo_clips/` were downloaded from Adobe Mixamo by the project owner. Mixamo's
terms allow them royalty-free inside a game (here they ship baked into `assets/clips.lbc`), but not redistribution of
the animation files on their own - leave that folder out of any public source release.

`tools/blender/base/BaseHuman.blend` was supplied by the project owner; it appears to be a ManuelbastioniLAB /
MB-Lab character. Characters generated with that tool are licensed CC-BY 4.0 or AGPL-3.0 depending on the
version used - check the licence of your copy before a closed-source release, and keep this attribution.

`tools/blender/makehuman/` holds MakeHuman II assets (hm08 base mesh, macro targets, default skeleton and weights),
released by the MakeHuman project under CC0 1.0; the project claims nothing over output made with them
(see `tools/blender/makehuman/LICENSE_makehuman.txt`). The sample models are therefore free to use.

`assets/env/` holds the environment's real materials (ambientCG) and prop models (Poly Haven), all CC0 (public
domain); every source is listed in `assets/env/CREDITS.txt`, and `tools/env/fetch_env.py` downloads and rebuilds the
folder. The kicks come from the CMU motion capture database (subject 135, see "Captured motion from the CMU database").
`src/ThirdParty/StbImageSharp/` is StbImageSharp (Public Domain or MIT), used to decode their JPEG textures.

### Developer switches

```bash
dotnet run -c Release -- --gallery out/                     # render design sheets (characters, arenas, close-ups)
dotnet run -c Release -- --menus out/                       # render every menu / story screen
dotnet run -c Release -- --autotest 4 60 out/ --master      # bot plays arena 4 for 60 s, forcing the Master phase
dotnet run -c Release -- --autotest 0 120 out/ --easy --record out/match.mp4   # films the bot's match as a 30 fps video with sound (needs ffmpeg)
dotnet run -c Release -- --autotest 0 60 out/ --lab --record out/lab.mp4       # hit lab: each gang blow on a passive Arjun, side camera, reaction log
LB_BALANCE=1 (with --autotest)                                # log centre of mass vs. feet per fighter and state
GUARD_TEST=1 dotnet run -c Release -- --gallery out/          # the guard, block and covers from four sides (GUARD_SOLVE=1 solves the arm angles)
PEN_TEST=1 dotnet run -c Release -- --gallery out/            # held poses on the skinned mesh: any arm passing into the trunk, head or other arm
PEN_FIX=folded|block|clap|point|brawl (with --gallery)        # the least change of the arm angles that clears it (FOLD_SOLVE=1: the folded arms)
LB_IMPACT=1 (with --autotest)                                 # where each blow's effects go vs. where the fist, foot or stick really touched
LB_MOTION=out/motion.csv (with --autotest --record)        # every fighter's bones + the camera path per frame (movement audit)
LB_NOPLANT=1                                                  # feet not planted (the old sliding feet), for comparison
LB_OVERLAP=1 (with --autotest)                                # log how deep bodies, limbs, sticks and items go into each other or the arena
dotnet run -c Release -- --autotest 0 32 out/ --lab --dodges --record out/dodges.mp4  # dodge lab: every dodge against a stick, then the counter
dotnet run -c Release -- --autotest 4 34 out/ --lab --gait --record out/gait.mp4     # gait lab: footwork, walk, jog, run filmed side-on (LB_GAIT=1 logs the feet)
STICK_IK=1 dotnet run -c Release -- --gallery out/          # solve the stick arm's keys (hand place + stick direction)
SWING_TEST=1 SWING_PATH=1 dotnet run -c Release -- --gallery out/   # swing film strips, tip speed, stick direction frame by frame
GRIP_FIT=1 dotnet run -c Release -- --gallery out/          # refit the power grip on the hand mesh for each handle
dotnet run -c Release -- --voices out/                      # write every synthesised voice sound as a WAV
HAND_TEST=1 dotnet run -c Release -- --gallery out/         # close-ups: hands (open, relaxed, fist)
FEET_TEST=1 / NECK_TEST=1                                   # close-ups: every footwear type / head, neck and collars
                       # extra flags: --easy / --hard, --god (invulnerable), --shots N
```

Best times are saved next to the executable in `lastbell_save.txt`.
