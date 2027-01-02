# PlotPhysics

**Chest and Butt motion for VRChat avatars.** PlotPhysics is a free Unity tool that sets up your PhysBones. The chest follows [NatuPy](https://github.com/mino-minomushi/NatuPy) by るー, a model fitted to finite-element simulations. Butt movement is our best guess based on simulations, with four Feels to choose from. For adult characters only.

**[Try it in your browser](https://nexrushvr.github.io/plotphysics/)** · [日本語](README.ja.md)

It adds its settings to your avatar and changes nothing else. Don't like it? Delete them and upload again: your old PhysBones are back.

> **AI-assisted:** built with help from AI coding tools.

![An avatar in a top. On one half, colours show how far the chest moves in the simulation.](docs/images/title.png)

> **Test coverage.** Tested in Unity on test skeletons and private copies of three real avatars. The author has worn the first version, the new skin weights and an earlier build of the present motion in VRChat with a headset, on one avatar each. The motion above 985 mL was checked in Unity only. Check in step 1 that the right breast bones were found. See the [known limits](#known-limits).

### Set up Butt

Turn on **Butt** and choose whether to **Also move the chest**. Use **Measure Butt** to fill **Size** per side, then pick a **Feel**. Calm moves the least. Natural is the default, with moderate movement tuned to be easy to see. Dance swings farther and keeps moving after landing. Anime deliberately amplifies the motion. **Thighs and hip sides too** also moves supported bones in those areas. At the middle of the in-game **Dial**, motion is as set in Unity. [Material and damping references](NOTICE).

## Install

You need Unity 2022.3 and the VRChat Avatars SDK 3.9.0 or newer. Nothing else. Below 3.10.6, the pull of swinging arms is left out, and the chest moves as in 0.2.0-beta.1.

**Is your SDK older than 3.9.0?** VCC and ALCOM then update it when you add PlotPhysics. If VRCFury is in the project, update that first, to 1.1435 or newer: older versions don't work with the newest SDK, and you can't upload until VRCFury is updated.

1. Open the [NexRush package page](https://nexrushvr.github.io/vpm/) and press **Add to VCC**. This works for VCC and for ALCOM. By hand, the address is `https://nexrushvr.github.io/vpm/index.json`.
2. Open your avatar project in VCC or ALCOM and add **PlotPhysics**. Version 0.3.1 is available on the stable channel. To try the test version 0.4.0-beta.1, turn on **Show pre-release packages** in the settings of VCC or ALCOM.

**Without VCC or ALCOM:** download the `.unitypackage` from the [releases](https://github.com/NexRushVr/plotphysics/releases) and drag it into Unity. To update it, delete the folder `Assets/PlotPhysics` first. The settings on your avatars stay. Install it one way only, never both: with both in the project, PlotPhysics stops and says which one to delete.

**Switching to VCC or ALCOM later?** Add the package there. The folder `Assets/PlotPhysics` should then disappear by itself. If it is still there, close Unity and delete it.

**Updated, and the first upload stands still at "Compiling Scripts" for minutes?** Close Unity (in Task Manager if it won't close), delete the folder `Library/Bee` in your project and open it again. Unity makes that folder new; nothing of yours is lost. This can happen once, after updating from 0.1.0-beta.1 in VCC or ALCOM, or after switching between the `.unitypackage` and VCC or ALCOM, in either direction.

Try it on a copy of your project first.

**Upgrading from before 0.3.0-beta.7?** Opening a scene keeps its saved settings. Butt motion can change on the next build, including with existing Natural, Dance and Anime settings. Set up shows a notice for retired Feels. On SDK 3.10.6 or newer, run Set up and apply it to enable the new chest front-back spring. See the [changelog](CHANGELOG.md#030-beta7).

## Use it

1. Open **Tools > PlotPhysics > Set up my avatar** and pick your avatar.
2. If a blendshape slider changes your chest size, set it in Unity first. In step 2, click **Measure my avatar**. It reads the current shape even if the bones stay put. If you change the slider, measure again and apply the new settings. Moving a slider in VRChat won’t retune the physics automatically.
3. Press **Put it on my avatar**, then **Preview**.
4. Happy? Save and upload as usual. Not happy? Press **Take it off**.

**Measured again, or changed something later?** Press **Update my avatar** in step 4, then save the scene. Until then your avatar keeps the old values.

[Guide with pictures](GUIDE.md) · Using an AI agent? [AGENTS.md](AGENTS.md)

Not sure what you like? Try it on the [web page](https://nexrushvr.github.io/plotphysics/), press **Copy recipe** there, then **Paste recipe** in the window.

### Check clothes

Open **Check clothes** in **Preview** after your outfit tools have finished. One run shows chest and Butt through sway, hop and stop. Pick the skin materials for difference bookmarks, or scrub the pictures on their own. Compare the moving frame with the full avatar at rest.

### What is worn

Choose what the character wears:

<!-- numbers:looks -->
| Loose low-cut top, nothing under it | Bikini | Top over a bra | Sports bra |
| --- | --- | --- | --- |
| ![Mannequin illustration in a low-cut top](docs/images/wear-top.png) | ![Mannequin illustration in a bikini](docs/images/wear-bikini.png) | ![Mannequin illustration in a top over a bra](docs/images/wear-bra.png) | ![Mannequin illustration in a sports bra](docs/images/wear-sports.png) |
| *No bra, or only a loose top* | *Bikini, or a fitted stretch top* | *Bra* | *Sports bra* |
<!-- /numbers -->

A loose, thin top gives no real support: under 1% less bounce when running. A tight, stretchy one holds roughly like a bikini. Both come from a separate cloth simulation, and the second is a rough estimate. The [web page](https://nexrushvr.github.io/plotphysics/) shows how much each one calms the movement at your size.

**Max support (estimate)** is for very tight compression tops: about 19% less movement than a sports bra. It comes from our own cloth simulation at three sizes, not from a measurement.

**Clothes you switch in the game:** in step 3, under **More options**, press **Look for clothes on the chest** and check the support of each garment. While one is worn, the chest moves with that support. The firmest one wins. This costs no synced bits, but one contact per garment and one for each support they add. It works with every menu tool that switches the garment's object on and off. A garment that is hidden in another way, for example by its material, isn't noticed.

### Chest bones

One bone per side works. So do two or three in a row, a main bone with a smaller one above it, and two bones in the same place that share the skin. If PlotPhysics can't tell which bone is the right one, it stops and asks you.

### Skin weights

Step 1 also checks how far the skin follows the chest bones, and says whether that suits realistic motion. Fine? Then leave your weights as they are. If not, the component **PlotPhysics Smooth body weight painting** can smooth them on the uploaded copy. It can also add chest bones to an avatar that has none. [How it works](GUIDE.md#skin-weights)

Prefer Blender? An [add-on](BLENDER.md) does the same there.

### Skin through clothes

**Fix outfit weight painting** can reduce skin poking through tight clothes when the chest or Butt bounces. Add it as a component, choose the pieces, and only the uploaded copy changes. It is off until you choose a piece. Look at your top in the game. [How it works](GUIDE.md#clothes-that-let-skin-through)

### In VRChat

You get a dial in your avatar's menu. The middle is what you set in Unity. Down is still, up is softest.

## PC and Quest

The parts it uses work on both. In step 3, choose **Light (Quest, crowded worlds)** to use the selected chest **What is worn** setting and leave out hand reactions, Dials and automatic outfit support. The four Butt Feels and **Belly too** still work. Both Butt springs stay active in Light.

<!-- numbers:cost -->
| Setup | Constraints | Synced bits |
| --- | --- | --- |
| Default chest with Dial on SDK 3.10.6 or newer, one / two bones per side | 25 / 27 | 8 |
| Legacy chest with Dial, one / two bones per side | 20 / 22 | 8 |
<!-- /numbers -->

- On the uploaded copy, the default chest setup uses two hidden PhysBones and two more for touch. Its old PhysBones are replaced. Check the setup window for your avatar's cost.
- An avatar has 256 synced bits in total.
- On Android and iOS, VRChat allows 8 PhysBones. An avatar above such a limit loses all of them there, also those of hair and tail. If PlotPhysics would take yours above it, the window asks first, and an upload for Android or iOS stops. Turning off **React to hands** saves 2.
- By VRChat's own counter these parts alone rate Excellent on PC, and Good or Medium on Quest. Your avatar's rank depends on everything on it.

To send your settings to a friend, choose **Copy share link** in step 4. Untick **Include the size** to keep your size private. Your friend can use **Paste recipe** in Unity or open the link to see the settings on the web page. The link holds the feel, the kind of top and the size if you leave it ticked, never the names of your avatar, bones or clothes. The web page also has ready settings to try and copy.

**Do you sell avatars?** Have buyers install PlotPhysics from VCC or ALCOM first for outfit support and updates. To offer a prefab buyers can use without the tool, choose **Save a finished copy** in step 4. It needs VRChat SDK 3.10.6 or newer. See the [guide](GUIDE.md#save-a-finished-copy) for what to include.

## Why

Typical chest PhysBones move the same whatever the avatar wears and whatever its size. The simulation doesn't, and PlotPhysics follows the simulation. That is nobody's fault: one setting can't know the size and the clothes. This is the average movement in one dance clip, at 534 mL, with the arms held still:

<!-- numbers:moves -->
| | No bra or loose top | Bikini | Bra | Sports bra |
| --- | --- | --- | --- | --- |
| Simulation (NatuPy) | 12.4 mm | 7.7 mm | 5.3 mm | 3.0 mm |
| Typical PhysBone settings | 11.8 mm | 11.8 mm | 11.7 mm | 11.7 mm |
| **PlotPhysics** | 10.9 mm | 7.5 mm | 5.3 mm | 3.3 mm |
<!-- /numbers -->

Typical settings: rounded values that move like the middle one of 15 avatars' own chest PhysBones. Replayed in Unity, not in a headset.

## How close is it

NatuPy is a model fitted to detailed physics simulations of one adult body. It was compared with those simulations, **not with people**. VRChat can't run it on an avatar, so PlotPhysics copies its motion with parts that VRChat allows.

0% means it moves like the simulation, 100% is no better than a chest that doesn't move.

<!-- numbers:chart -->
![Chart: on average PlotPhysics is closer to the simulation than each of the 15 avatars with their own chest PhysBones. Dances with still arms: 46% off, middle avatar 174%. Dances with real arms: 60% against 131%. Running: 55% against 143%.](docs/images/chart-close.png)

The avatars come from one PC and are not a random sample. In 64 of 12,312 single comparisons an avatar's own setting was as good or better, mostly with a sports bra. Our weakest clip is the sway with real arms: 89% off, against 116% for the middle avatar.
<!-- /numbers -->

### A guess, or a matter of taste

- **Strength** only multiplies the movement. 100% is what the simulation says.
- **Softness** above 1 was never compared with a detailed simulation.
- **Sizes in between** are blended from their two neighbours, and can move a little livelier than both.
- **Sizes above 985 mL** are scaled up from smaller ones. 1,200 mL lies between checked sizes, 1,500 mL was compared with a second simulation, and 1,900 to 3,000 mL are a guess. The window tells you which one you have.
- **At 985 mL,** the bikini, bra and sports bra settings are scaled up from 744 mL, because NatuPy's own ones hardly differ there.
- **Max support** is an estimate.
- **Tops** come from a separate cloth simulation with [evolved-bra](https://github.com/Yu-muimi/evolved-bra). NatuPy has no case for them.
- **Lying down, hanging upside down and raised arms** are outside what NatuPy was made for.
- **The measured size** is an estimate. Body sliders count in full, but a chest that is big in the model itself can read 10 to 30% too small. If the outline in the window doesn't fit your avatar, trust your eye.

## Known limits

- Clothing does not change Butt motion.
- Stick snap turns can swing the chest for about half a second.
- Raising a leg far sideways can expose skin through tight jeans with any Feel.
- Big hops with Anime can expose skin through tight clothing.
- An avatar root rotated by 90° or Butt bones displaced by about 30 mm can change how far or in which direction the Butt moves.
- **Avatars that already have another breast physics add-on:** use only one of them. Such an add-on may do its work only during the upload. PlotPhysics checks for that at the end of the upload and stops it. The window, the preview and **Test the upload** can't see it.
- **Not checked yet:** a Quest headset, what friends see, and a real avatar with a single breast bone per side.
- Sizes go from 100 to 3,000 mL per side. We found no measurements of people above about 1,030 mL. The match is weakest up to 200 mL, in sports bras from 534 mL up, and in loose tops from about 860 mL up. NatuPy calls its own sports bra results not reliable yet.
- **Single hops:** in the vertical motion test before the front-to-back update, the chest moved 93 to 105% as far as in the simulation with the dial in the middle, and 99 to 102% with the dial all the way up, on average over the nine sizes up to 985 mL. Single sizes go from 76% (985 mL without a bra) to 129% (534 mL in a sports bra) in the middle, and from 79% (985 mL without a bra) to 121% (534 mL without a bra) all the way up. Between 860 and 1,200 mL without a bra it is 76 to 96%, and there the shape of the movement is still only a rough match. Above 985 mL we made the targets ourselves.
- Up to 985 mL, some dances move more than the simulation, by about 12 to 23%. Too much? Turn the dial down.
- **Above 985 mL,** a lively test dance reaches 64 to 104% of our targets in a loose top, least at 3,000 mL, and 85 to 127% with more support.
- **Sideways in a hop, without a bra:** in the simulation the chest also moves sideways, by 25 to 94 mm from 534 mL up. We leave most of that out, it moves 3 to 11 mm. With linked clothes, 860 and 985 mL still swing in and out by 37 to 50 mm in step with the hop, and 635 mL (dial all the way up), 1,200 and 1,500 mL swing more than in the last version, by 5 to 21 mm.
- **Linked clothes from about 740 to 920 mL:** while no bra or top is on, the chest hangs off by up to 8 mm as long as the avatar moves at a steady jog.
- Forward and back movement is smaller than what studies measured on running women. *Fine tuning* has a setting for it.
- After a teleport of 5 m the chest can swing out by up to 75 mm, 150 mm at the softest setting, for up to 1.2 seconds. With linked clothes at 985 mL it can be 102 and 126 mm. Above 985 mL it can be 140 and 176 mm, for up to 1.8 seconds.
- **New skin weights** bring next to nothing in a sports bra. Clothes stay in step with them, no more: clothes that never fitted stay that way. For chests above 985 mL they use the pattern of 985 mL, and the check in step 1 may call weights fine that aren't.
- Skin doesn't ripple and hands leave no dents.
- The outside of loose skirts doesn’t follow Butt motion yet.
- **Fix outfit weight painting:** A few tops get a small spot at the side of the chest, sometimes without a warning. Look at your top in the game. It does not help clothes that have no room over the skin. Loose skirts are left alone. Clothes that move on bones of their own are hardly helped. A top reduced to a quarter of its triangles may need more room over the skin. If two meshes could both be the body, the window asks which one it is. On avatars whose body is deleted under the clothes there is nothing to copy from, those pieces stay as they are.
- Clothes move along when they follow the same bones. Check for skin poking through with the dial turned all the way up.
- Modular Avatar's *Manual bake* leaves PlotPhysics out. Use Play or a normal upload.
- Does your avatar's own animator have a broken link? Unity then repeats its red line for our copy: "Broken text PPtr in file(Assets/_PlotPhysicsTemp/…". It does no harm.

## What happens to the PhysBones you have

Two sets of physics on one chest would fight. So on the copy that is uploaded:

- PhysBones on the breast bones are **replaced**, also the ones an outfit brings along. How far away they react to touch, their colliders and who may touch them are kept.
- PhysBones that start at the chest bone or higher up the skeleton are told to **skip** the breasts.
- Ribbons and jewellery that hang below stay **as they are**.

The component lists all of them before you upload. **Your scene and your files are not changed.** If you use another chest physics tool, remove it first and use one at a time.

## Remove it

1. Delete the PlotPhysics component from your avatar and upload again. Your old PhysBones are back, because they never left your scene.
2. To remove the tool as well, remove **PlotPhysics** from the project in VCC or ALCOM. If you used the `.unitypackage`, delete the folder `Assets/PlotPhysics` instead.

Keep this order. If the tool goes first, an empty "missing script" entry stays on the avatar. It does no harm, and Unity can remove it.

## Good to know

- **Adult characters only.** The data describes adult bodies. Nothing is built until you confirm it.
- **No data is collected.** The tool needs no account and no internet. The web page loads nothing from other sites and keeps your settings in your browser.
- As NatuPy asks: don't use it for medical decisions, or to claim what a garment does.
- It works next to VRCFury, Modular Avatar and Avatar Optimizer, and needs none of them.
- PlotPhysics is not affiliated with VRChat. VRChat didn't make or check it.
- Something wrong? [Tell us here](https://github.com/NexRushVr/plotphysics/issues/new/choose). You need a free GitHub account for that.

## Credits and licence

None of the people below made, checked or endorsed PlotPhysics. Mistakes are ours.

### Built on

- **[NatuPy](https://github.com/mino-minomushi/NatuPy)** by るー ([@ru__ru__ru__ru](https://x.com/ru__ru__ru__ru)), MIT License. This is the chest motion that PlotPhysics copies. Our settings are fitted to its output, the size measuring uses its 19 rest points, and the web page runs its equations. Without it this tool would not exist.
- An early private version of Butt was tuned against [MomoPhys (MIT)](https://github.com/Myriad-Games-2024/MomoPhys/tree/e0c8feba10e08944fc4941925c5801924c8a1645). The package includes no material from it.
- **[evolved-bra](https://github.com/Yu-muimi/evolved-bra)** by Yu-muimi ([@Yu_muimi](https://x.com/Yu_muimi)), MIT License. We ran its simulation to find out how much a top holds.
- **[gait-motion-lab](https://github.com/na-bey/gait-motion-lab)** by na-bey, MIT License. One of NatuPy's running motions is based on it, and the run on our web page takes its timing from that motion.

### Ideas and research we learned from

- **[OpenOPPAI](https://openoppai.com/)** by NyxYujin, a parody with a physics demo and sliders, demo code under the MIT License. It gave us the idea for our web page.
- **[NeDO](https://github.com/zhojyu/nedo)** by Jingyu Zhou and others, a learned solver for cloth and other soft things ([paper](https://arxiv.org/abs/2612.31513)). We looked at it while working on tops.
- **ノブりん ([@noburin_0000](https://x.com/noburin_0000))**, who shows tests [with cloth](https://x.com/noburin_0000/status/2137817627871613368) and [with contact](https://x.com/noburin_0000/status/2137867762408226869) on X.
- The pictures of NatuPy and evolved-bra, where colour shows how far something moves or how firm the fabric is.

### Similar free tools for VRChat

- **[Softform](https://github.com/zillazh3/Softform)** by zillazh3, MIT License: PhysBone presets for breasts and glutes, with gravity and touch.
- **[OpenOPPB](https://github.com/Harukoto-Project/OpenOPPB)** by Harukoto Project, Apache-2.0: chest PhysBones with sag, squish and sway, installed from a Unity menu.

### Measurements on people

We used these studies to compare NatuPy's movement with real people. The web page shows their numbers.

- Milligan, Mills and Scurr 2014, [Breast support performance during short and prolonged running](https://ojs.ub.uni-konstanz.de/cpa/article/view/5917): how far it moves without a bra and in bras with low and high support.
- Milligan and Scurr 2015, [Measurement of breast motion across the breast surface leads to better recommendations for breast support](https://ojs.ub.uni-konstanz.de/cpa/article/view/6486): the same at larger sizes, without a bra.
- Risius and others 2017, [Understanding key performance indicators for breast support](https://doi.org/10.1080/02640414.2016.1194523): how far the body bounces while running without a bra.
- White, Scurr and Mills 2013, [Breast support implications for female recreational athletes during steady-state running](https://ojs.ub.uni-konstanz.de/cpa/article/view/5600): bounce, step rate and turning of the upper body while running in a bra.

### Licence

PlotPhysics is free under the [MIT License](LICENSE), Copyright (c) 2026 NexRush. The licences of the work it contains are in [NOTICE](NOTICE). The title picture shows the author's own avatar and is not under the MIT License. Changes are listed in the [changelog](CHANGELOG.md).

<!-- numbers:addon -->
The Blender add-on is a separate download with a licence of its own, the GNU General Public License, version 3 or later. That changes nothing for the Unity package or for your avatars.
<!-- /numbers -->
