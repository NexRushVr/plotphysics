# Set up your avatar, step by step

No AI agent, no account, no internet, no script. You do every step yourself in one Unity window. · [日本語](GUIDE.ja.md) · [Back to the start](README.md)

Words in **bold** are the names you see in the window.

**Before you start:** [install PlotPhysics](README.md#install) and open the scene with your avatar in a copy of your project. The avatar must be an adult character.

Open **Tools > PlotPhysics > Set up my avatar**. Pick your avatar at **Avatar**, or drag it there from the Hierarchy. The list at the top right changes the language.

You can go back a step at any time. Nothing is changed before step 4.

## Step 1: Check

![Step 1: what the tool found](docs/images/guide-1-check.png)

1. Tick **This character is an adult**. Only you can confirm this.
2. Look at **Left bone** and **Right bone**. Left and right are as the avatar sees it.
3. If the window says that both chest bones were found, press **Next**.

One bone per side works, and so do several: two or three in a row, a main bone with a smaller one above it, or two in the same place that share the skin. The two fields show one bone per side. The others move along as they should.

Open **Details** to see how many of your PhysBones will be replaced on the uploaded copy. The avatar in your scene keeps them.

At **Skin weights** the window also says whether the skin follows the chest bones well. More about that [further down](#skin-weights).

If something is wrong:

| You see | Do this |
| --- | --- |
| No bones were found | Open the avatar in the Hierarchy and look below `Hips`, Spine and Chest for names like Breast, Boob or Bust. Drag the left and the right one into the two fields. If the window suggests a pair, press that button. |
| The wrong bones | Drag the right ones into the two fields. **Go back to automatic** undoes it. |
| The avatar has no such bones | They can be added on the uploaded copy: see [Skin weights](#skin-weights). |
| You changed something on the avatar | Press **Look again**. |

## Step 2: Size

The size is the volume of **one side** in millilitres (mL), on a body 1.70 m tall. A bigger chest swings slower and further. There are three ways to find it, and you can mix them.

Check **Body height (m)** first: from the floor to the top of the head, without hair or ears. The size depends on it. **If the number and your eye disagree, trust your eye.**

### Measure it

![Step 2: the measured size with its range](docs/images/guide-2-measure.png)

1. Set your avatar's body sliders the way you wear them, and hide the clothes.
2. Press **Measure my avatar**.
3. You get one number with a range, for example "About 280 mL per side (210 to 400 is possible)". The size is also drawn on your avatar. If it fits, go on. If not, drag the arrow.

Changed a body slider? Measure again. If PlotPhysics is on your avatar already, press **Update my avatar** after that and save the scene. Until then your avatar keeps the old size.

How exact is it? Take it as an estimate that is often a quarter off. An unusually round chest measures too small, and so does a big one that is part of the model itself. If the outline sits inside the skin, drag it out by hand. What body sliders add is counted in full. On 17 of 18 common avatar bodies the button landed within one tested size of a simulated match by eye, but the two share some of their maths. Against an independent method it was 10 of 19. If something makes the number unsure, an orange box says why.

### Match it by eye

![Step 2: the outline on a test body, from the front and from the side. Left too small, middle fits, right too big](docs/images/guide-2-outline.png)

1. Press **Show the outline on my avatar**. Lines appear over your avatar in the Scene view.
2. Press **From the side** first, then **From the front**.
3. Drag the arrow until the outline fits. Strong lines stick out of the avatar, faint lines are inside it. It fits when you see about as much of both.

Do the lines sit too high or too low? Open **Is the outline in the wrong place?** and move them.

### Type it

![Step 2: the size as a number, and the body height](docs/images/guide-2-type.png)

Move the slider or type the number. The sizes with settings of their own are under **More**, at **Sizes to pick**. Above 985 mL the window says how sure a size is, down to "a guess". The window compares the volume with everyday things:

| Size, one side | About as much as |
| --- | --- |
| 250 mL | a large apple |
| 534 mL | a half-litre bottle of water |
| 744 mL | a wine bottle |

This compares volume only. It is **not a bra size**.

In our simulation, a very large chest without a bra rises less on stairs and big hops than NatuPy predicts.

You don't need an exact number. Pick the nearest size, finish, look at the preview, then come back and try the next one.

## Step 3: Feel

![Step 3: what is worn, strength and softness](docs/images/guide-3-feel.png)

1. **What is worn:** choose **No bra, or only a loose top**, **Bikini, or a fitted stretch top**, **Bra** or **Sports bra**. **Max support (estimate): very tight compression** is firmer than a sports bra, and only an estimate. [More about them](README.md#what-is-worn).
2. **Strength (%):** 100 is what the simulation says. 0 does not move.
3. **Softness:** 1 is normal, 2 is twice as soft.
4. **A dial in my in-game menu** lets you turn the motion up and down while you play. **React to hands** lets it give way when a hand bumps into it.

Too much movement? Lower the strength, or choose more support. Too stiff? Raise the softness. If you are not sure, leave everything as it is.

### Clothes you switch in the game

![Step 3: a list with two garments and the support of each](docs/images/guide-3-clothes.png)

You only need this if your menu switches clothes on and off, and you want the chest to move with them.

1. Open **More options** and press **Look for clothes on the chest**. Or press **Add clothing** and drag a garment in from the Hierarchy.
2. Only clothes that seem to hold the chest are added. Check **Its support** for each one: the window guesses it from the name. A jacket or another loose layer needs no entry.
3. At **What is worn**, choose what is left when all of these clothes are off.

While one of these garments is on, its support counts instead, also if it is softer. If several are on, the firmest one wins. The garment's object must be switched on and off. One that is only made invisible isn't noticed.

### Arm swing

**Follow arm swing**, under **More options**, adds the small pull of swinging arms. It needs VRChat SDK 3.10.6 or newer. On an older one it is left out, and the window says so.

### Paste a recipe

**Paste recipe** fills in size and feel from the [web page](https://nexrushvr.github.io/plotphysics/). Press *Copy recipe* there first. The window lists every value that changes. A size you measured or set yourself stays, unless you press the button that takes the one from the recipe. You don't need the web page.

## Step 4: Ready

![Step 4: the avatar's rank and the settings](docs/images/guide-4-ready.png)

1. The first sentence says whether your avatar's rank changes on PC and on Quest. **Details** lists what happens on the uploaded copy, and the cost.
2. Press **Put it on my avatar**. If this would take your avatar above VRChat's limits for Android and iOS, the window says what you would lose there, and you have to tick a box first.
3. Press **Preview** to see it move, and **Stop the preview** when you're done. The Scene view turns to the chest; **Look at the chest** brings it back there. Nothing from the preview is kept.
4. Press **Test the upload** if you want. It builds a copy, checks it and throws it away. Nothing is uploaded. It can't see what other tools do later in a real upload.
5. Save the scene with Ctrl+S and upload the way you always do. The window never uploads for you.

**Changed your mind?** Go back, change it, and press **Update my avatar**. As long as the window says "Not on your avatar yet", your avatar has the old values. Or press **Take it off**: your avatar is then as it was before.

## Share your settings

In step 4, press **Copy share link** and send the link to your friend. To leave out the size, clear the size checkbox first. **See it on the web page** opens the settings and preview.

Your friend can use **Paste recipe** with the link or its code. A size you measured or set by hand can stay, with a button to take the shared size. Garment links, bones, dials and adult confirmation stay with each avatar.

## Save a finished copy

![Save a finished copy in step 4](docs/images/guide-4-finished.png)

For outfit support and updates, ask buyers to install PlotPhysics through VCC or ALCOM. To offer a prefab they can use without the tool, apply your settings and press **Save a finished copy** in step 4. Choose a parent folder under Assets and confirm that the character is an adult. Both projects need VRChat SDK 3.10.6 or newer.

Include the new folder, including its licence and notices, along with the avatar assets in **Dependencies.txt**. The buyer can use the **PlotPhysics** dial in the Expressions menu if you kept it on. An outfit added later with its own chest PhysBones swings on its own.

Later PlotPhysics fixes reach the original setup through updates. To pass a fix on to buyers, update PlotPhysics and save a fresh copy. Save again after any change to the body, bones, FX, menu or parameters. Save each PC or Android version separately. Every save creates a new prefab. Changes a buyer made to an older copy stay there and must be made again on the new copy.

## Skin weights

Skin weights say how far the skin follows each bone. Step 1 checks those of the chest and tells you what it thinks. It only looks.

- *Fine:* leave them as they are. New weights would not look better.
- *Could be better:* finish the four steps first. Then click your avatar, press *Add Component* and choose *NexRush > PlotPhysics Smooth body weight painting*. Move the slider **New weights (%)** to 100 and compare **Before** and **After** in the Scene view. 0 takes you back.
- *No breast weights:* the same component can make them. If the avatar has no chest bones at all, add the two components yourself: *NexRush > PlotPhysics*, where you tick **This character is an adult**, and *NexRush > PlotPhysics Smooth body weight painting*, where you tick **Add chest bones**. After that the window works as usual.
- *Not checked:* if the window names *Read/Write*, turn it on in the import settings of the model, then press **Look again**.
- *Body cut away under the clothes?* Many finished avatars have that. Then the chest weights can't be checked, and new weights have no effect: skin and clothes stay as they are. If each side has more than one bone, the tool can't read how they share the movement either. It then uses a safe guess and tells you in step 4. Does the chest move well? Then nothing has to be done.

![Chart: what new weights would bring on 24 avatar bodies, in the simulation. On the 7 bodies where the check says "could be better" the motion gets 0.8 to 2.4 mm closer. On the 17 where it says "fine" it is between 0.2 mm worse and 0.4 mm closer.](docs/images/chart-weights.png)

Your own meshes are never changed, only the copy that is uploaded. To touch up by hand, press **Paint in the Scene view**. Drag adds, Shift removes, Ctrl smooths, Ctrl+Z undoes.

Prefer Blender? The [add-on](BLENDER.md) does the same there, and changes your file instead of the uploaded copy. Use one of the two, not both.

<!-- numbers:addon -->
Licence of the add-on: GNU General Public License, version 3 or later.
<!-- /numbers -->

Good to know:

- So far one person has worn new weights in a headset, on one avatar.
- In a sports bra the difference is small.
- Clothes stay in step with the new body weights, no more. Clothes that never fitted, or that let skin through while you stand still, stay that way.
- Armour is recognised by its weights: a piece that hangs on the chest bone alone is left as it is. A normal top weighted like that is taken for armour too, and then skin can show through. The list in the inspector says *stiff, stays as it is* next to it. There is no switch for that yet. Give such a top some weight on the chest bones in Blender first.
- To decide it yourself for one garment, put it under **Clothes to leave alone**. Do that for half-stiff pieces such as a corset if you don't like how they move, and for all armour on an avatar without chest bones, where the tool can't recognise it.
- The weights fit the body shape you upload. If you make the chest much smaller with a slider in the game, they fit a little less well.
- For chests above 985 mL, the check and the new weights use the pattern of 985 mL.

## Clothes that let skin through

Tight clothes can let skin poke through when the chest or Butt bounces. **Fix outfit weight painting** makes a garment move like the skin below it. Try it only if you see skin come through.

1. Click your avatar, press *Add Component* and choose *NexRush > PlotPhysics Fix outfit weight painting*. It goes on the same object as *PlotPhysics*.
2. Press **Look for skin**. It tries every piece in motion. This takes about a minute or two, and you can cancel.
3. Press the button *Fix these* to set *Copy from body* on the pieces that show skin, or choose it for a piece yourself. Compare *Before* and *After* in the Scene view.
4. Upload as usual, then look at your top in the game.

Each piece has three choices: *Leave as it is*, *Copy from body* and *Keep stiff*, for armour and other hard parts. Nothing changes until you choose. Only the uploaded copy changes; your outfit files stay as they are. The list for the Butt shows when the Butt is on.

Good to know:

- A few tops get a small spot at the side of the chest, sometimes without a warning. Look at your top in the game.
- It does not help clothes that have no room over the skin.
- Loose skirts are left alone. Clothes that move on bones of their own are hardly helped.
- A top reduced to a quarter of its triangles may need more room over the skin.
- If two meshes could both be the body, the window asks which one it is.
- On avatars whose body is deleted under the clothes there is nothing to copy from, those pieces stay as they are.

## In VRChat

Open your Action Menu and find PlotPhysics. The middle of the dial is what you set in Unity. Down is still, up is softest.

In a replay test, a smaller scaled avatar's chest reacted more sharply to sudden stops and falls. On a much larger one it reacted more softly.

Turn it all the way up once, in front of a mirror, and check that no skin pokes through your clothes. If it does, lower the strength or choose more support.

## Something looks wrong

First press **Test the upload** in step 4. It checks your avatar and says what to do. After every change, **upload again**: what is on VRChat doesn't change by itself.

| You see | Why | Do this |
| --- | --- | --- |
| **1. Nothing moves** | The dial is all the way down, **Strength** is 0, or the upload is older than your change. Modular Avatar's *Manual bake* also leaves PlotPhysics out. | Turn the dial to the middle. Press **Preview** in Unity. If it moves there, upload again the normal way. |
| **2. The upload stops** | PlotPhysics stops when it would have to guess, for example when several bones could be the chest or the dial doesn't fit into the avatar's 256 synced bits. | Press **Test the upload** and follow the message. Dial doesn't fit? Turn off **A dial in my in-game menu**, or free some parameters. If the test goes well but the upload stops, it was probably another tool: look for the first red line in the Console. Does it say that the avatar already has another breast physics add-on? Then use only one of the two. |
| **3. The wrong part moves, or only one side** | The bones were found by their names, and the names were misleading. | In step 1, drag the right bones into **Left bone** and **Right bone**. |
| **4. Clothes swing on their own, or skin pokes through** | The outfit has its own PhysBones on chest bones with other names, so it moves twice. Or it was made for less movement. | Click your avatar and look at the PlotPhysics component: is the outfit's chest PhysBone in the list of those that are replaced? If not, remove it from the outfit, in a copy of your project. For skin, lower **Strength** or choose more support. For a tight garment, try [Fix outfit weight painting](#clothes-that-let-skin-through). |
| **5. The support doesn't change with the clothes** | The garment isn't linked, or your menu only makes it invisible. | Link it in step 3 under **More options**. Your menu has to switch the garment's object on and off. |
| **6. A menu toggle no longer switches off** | The avatar mixes animations with *Write Defaults* on and off. PlotPhysics uses the setting that most of your avatar uses. | Duplicate your avatar with Ctrl+D, hide the original, press **Take it off** for the copy and try it in Play mode. Still stuck? Then the mix was there before. If you use VRCFury, its *Fix Write Defaults* can repair it. Only stuck with PlotPhysics? Please report it. |
| **7. Too much or too little, or wrong after a body slider** | The size is fixed when you set it up. It doesn't follow a chest slider in your game menu. | Set the slider the way you wear it, press **Measure my avatar** again, then **Update my avatar**. Use the dial for small changes in the game. |
| **8. A friend sees something else, or it looks different on a clone** | Each viewer’s device calculates motion independently. We haven’t verified how closely a friend’s view or an Echo Easy clone matches your movement in VRChat. | Ask your friend to show your avatar fully in their safety settings. Still different? Please report what each of you sees. |

**Not in the list?** Press **Copy problem report** in any step of the window and paste it [into a report](https://github.com/NexRushVr/plotphysics/issues/new/choose). It holds versions, settings and counts, no names and no paths. If the upload stops, add the file `Logs/PlotPhysics/last-build.txt` from your project folder: it says how far the build came. It names bones and clothes, so read it first. Reports are public and need a free GitHub account.

**Going back:** press **Take it off** and upload again. Your old PhysBones were never removed from your scene.

## Without the window

The component has the same settings, in English only.

![The PlotPhysics component in Unity](docs/images/component.png)

1. Click your avatar in the Hierarchy: the top object, the one with the *VRC Avatar Descriptor*.
2. Press *Add Component* and choose **NexRush > PlotPhysics**.
3. Tick **This character is an adult**, then choose the size and what is worn.
4. Read the box at the bottom. If it says *Ready*, upload as usual.

## Building it by hand, without PlotPhysics

The [web page](https://nexrushvr.github.io/plotphysics/) also shows plain PhysBone values that you type into Unity yourself. You need nothing from us for that. It takes longer and is less exact.

In the [comparison with the simulation](README.md#how-close-is-it), the avatar's own bones get about 70% for dancing with still arms and 80% for running. With three added objects per side it is about 50% and 70%.

<!-- numbers:by-hand -->
PlotPhysics gets 46% for the same dances and 55% for running.
<!-- /numbers -->

These numbers come from the page's own copy of the physics. A script in Unity agreed with them to within 2 points on average. Nobody has built one by hand on a real avatar yet. At full running speed the chest can also shake: about 1 mm on a single bone, up to 5 mm on two bones in a row, and with the three added objects 4 to 6 mm in a bra and 12 to 16 mm without.
