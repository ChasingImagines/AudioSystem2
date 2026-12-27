# AudioSystem 2

[Türkçe](README.tr.md)

Sounds and music for Unity games. Make a sound once as an asset, choose it in the Inspector, play it with one line.

![Choosing the sounds Combat/Hit and Player/Footstep for two fields of a Player component, from the list and by searching](Documentation~/images/select-sound.gif)

## What is it?

In Unity, a sound usually ends up as clips, a volume and a random pick inside every script that plays it. Adjusting it means finding all of those places. Here the script only says **when and where**; the asset decides **how it sounds**:

```csharp
// Without the package, in every script
[SerializeField] private AudioClip[] hitClips;
[SerializeField] private float hitVolume = 0.8f;
AudioSource.PlayClipAtPoint(hitClips[Random.Range(0, hitClips.Length)], transform.position, hitVolume);

// With it
[SerializeField] private Sound hit;
hit.Play(transform.position);
```

There are only two things to know:

- A **Sound** is one thing you hear, such as `Hit`. It holds its clips, volume, pitch and whether it loops.
- A **Sound Group** is an asset that contains related sounds, such as `Combat`, and the settings they share.

The package takes care of the rest: it reuses audio sources, never plays the same variation twice in a row, keeps a crowd of enemies from playing the same sound twenty times at once, and shows [why a sound was not heard](#why-was-a-sound-not-heard). There is no manager object to place and no list to register sounds in.

## Installation

In the Package Manager choose **Add package from git URL…** and enter:

```
https://github.com/ChasingImagines/AudioSystem2.git#1.1.0
```

Declared for Unity 2022.3 and newer. Tested with Unity 6000.3.

## How to use it

**1. Create the sounds.** Create a group with **Create > AudioSystem 2 > Sound Group** and drop audio clips onto it. Numbered clips such as `hit_01`, `hit_02` become one sound with variations.

![Dropping five audio clips onto a sound group creates two sounds, footstep and hit, with their variations](Documentation~/images/create-sounds.gif)

**2. Add a field and play it.**

```csharp
using UnityEngine;
using Yasin.AudioSystem2;

public class Player : MonoBehaviour
{
    [SerializeField] private Sound hit;
    [SerializeField] private Sound footstep;

    public void TakeDamage() => hit.Play(transform.position);
}
```

**3. Choose the sound in the Inspector.** Click the field and pick from the list or type to search, as shown at the top. The buttons next to it listen to the sound (**▶**), show its asset (**⊙**) and create a new sound (**+**). Audio clips can also be dropped onto the field.

**4. Adjust it whenever you like.** Select the group and change the volume, range or clips. No code changes, and it works while the game runs.

## Playing sounds

| Call | Heard |
|---|---|
| `sound.Play()` | Equally loud everywhere: menus, the player's own feedback |
| `sound.Play(position)` | From a place in the world |
| `sound.Play(transform)` | From an object, moving with it |

Each returns a `Playback`, which you can ignore for short sounds:

```csharp
Playback rain = rainLoop.Play();
rain.Stop(fade: 1f);

engine.Play(transform).SetPitch(1.2f).SetVolume(0.5f);
```

A `Playback` stays safe to use after its sound has ended; its calls then do nothing.

Sounds continue when the scene changes. To end them all, for example when returning to the main menu:

```csharp
Sound.StopAll();          // everything except music
Sound.StopAll(fade: 1f);
```

If a followed object is destroyed or deactivated, a loop fades out and any other sound finishes where it is.

## Sound settings

Each sound has its clips, a volume, a pitch range and **Loop**. The rest comes from the group, and a sound can replace any of it:

| Setting | Default | Effect |
|---|---|---|
| Range | 30 m | Distance at which the sound becomes silent |
| Cooldown | 0.05 s | Time before the same sound can start again |
| Limit | 4 | How many of the same sound play at once; one more cuts off the oldest. 0 is unlimited |

Loops ignore cooldown and limit, because each is started and stopped on purpose.

The group also has a volume, an optional Audio Mixer group, and **Play While Paused**.

## Music

```csharp
Music.Play(battleTheme);         // crossfades from the current piece in 1 second
Music.Play(menuTheme, fade: 3f);
Music.Stop();
```

One piece plays at a time and continues across scenes. Playing the current piece again does not restart it. A sound with several clips becomes a playlist in random order.

## Volume

Connect sliders from 0 to 1 directly. No Audio Mixer is needed.

```csharp
AudioVolume.Master = 0.8f;
AudioVolume.Effects = 0.5f;
AudioVolume.Music = 0f;
```

The values are not saved between sessions; store them with your other options.

## Pausing

Use Unity's own switch:

```csharp
AudioListener.pause = true;
```

Effects stop and continue later. Music keeps playing, and so do groups with **Play While Paused**, which is meant for menu sounds.

## Why was a sound not heard?

**Tools > AudioSystem 2 > Monitor** lists what is playing and what happened to every recent request in play mode. Problems are orange. Click a row to select the object the sound was played on.

![Filtering the recent sounds to those that were skipped, with the reason for each](Documentation~/images/monitor.gif)

**References** searches saved scenes, prefabs and assets, including scenes that are not open. It lists where sounds are used, which are unused and which files point to deleted sounds.

## Bulk editing and AI agents

The **CSV** menu of the window exports every sound to one table and imports it again, to adjust many sounds at once in a spreadsheet or with an AI. The import lists its changes before applying them, never deletes sounds, and changes nothing if a row is invalid.

```csv
sound,clips,volume,pitch,loop,range
Combat/Hit,Assets/Audio/hit_01.wav|Assets/Audio/hit_02.wav,0.8,0.9-1.1,false,
Ambience/Rain,Assets/Audio/rain.wav,0.4,1,true,60
```

An empty `range`, `cooldown` or `limit` uses the value of the group. In Excel, open the file through **Data > From Text/CSV** and import every column as text, so that Excel does not reformat it.

With `com.unity.pipeline` installed, the same operations are available on the command line:

```sh
unity command audiosystem export
unity command audiosystem import --file sounds.csv --dry-run true
unity command audiosystem monitor
```

[AGENTS.md](AGENTS.md) describes all of it in a form meant for AI agents; point yours to that file.

## Limitations

- Plays `AudioClip`s. Audio Random Containers are not supported.
- One Audio Listener.
- No occlusion, adaptive music or beat synchronization. If you need those, use FMOD or Wwise.
- References requires the default *Force Text* asset serialization.

## Differences from the first AudioSystem

This is a rewrite of [AudioSystem](https://github.com/ChasingImagines/AudioSystem) with its own namespace and asset format. Both can be installed side by side; there is no automatic migration.

| | AudioSystem | AudioSystem 2 |
|---|---|---|
| A sound is | An entry in a catalog, found through an `AudioKey` | An asset, referenced directly |
| Project setup | A registry lists every catalog and is preloaded | None |
| Clips loaded | Those of every sound, at startup | Only those of sounds that are referenced |
| Variations | An Audio Random Container (Unity 6) | Several clips in the sound, never the same twice in a row |
| Shared settings | Only the mixer group | On the group; a sound replaces what differs |
| Distance | Becomes quieter, never fully silent | Silent at the range |
| At the limit | The new sound is refused | The new sound plays, the oldest is cut off |
| Followed object destroyed | A loop keeps playing | A loop fades out |
| Volume controls | Require an Audio Mixer | Work without one |
| Finding problems | – | Window that states why a sound was not heard |
| Bulk editing | – | CSV and command line |

Only the first version has: Audio Random Containers, pausing a single sound, and music from a clip without an asset.

### In code

| AudioSystem | AudioSystem 2 |
|---|---|
| `AudioKey` | `Sound` |
| `Play(position)` | `Play(position)` |
| `PlayUI()` | `Play()` |
| `handle.Follow(target)` | `Play(target)` |
| `PlayMusic`, `StopMusic` | `Music.Play`, `Music.Stop` |
| `StopAllSounds()` | `Sound.StopAll()` |
| `SetMasterVolume`, `SetSFXVolume`, `SetMusicVolume` | `AudioVolume.Master`, `Effects`, `Music` |

### Performance

| | AudioSystem | AudioSystem 2 |
|---|---|---|
| Start a sound | 9.3 µs | 4.6 µs |
| Request refused by the cooldown | 0.65 µs | 0.11 µs |
| Update of one playing sound, per frame | 0.06 µs | 0.25 µs |
| Memory allocated per sound | 0 | 0 |
| `AudioClip`s loaded at startup, with 100 in the project and 3 in use | 100 | 3 |

The update costs more because volumes, fades and settings are applied every frame, which is what lets you adjust them while a sound plays. With 24 sounds playing it takes about 0.006 ms per frame.

Linux player, Mono, Unity 6000.3, Ryzen 5 4600H, 24 sounds at once, 100 sounds in the project. Medians, averaged over three runs.

## License

[MIT](LICENSE.md)
