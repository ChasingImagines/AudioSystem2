# AudioSystem 2

[Türkçe](README.tr.md)

Sounds as assets for Unity: drag one onto a field and play it.

![Dropping five audio clips onto a sound group creates two sounds, footstep and hit, with their variations](Documentation~/images/create-sounds.gif)

The code says **when and where** a sound plays, the asset says **how it sounds**. Changing the volume, adding a variation or making a sound carry further never touches code.

- **No setup.** No registry, string ids, manager object or `Resources` folder. A sound is an ordinary asset reference.
- **Two concepts.** A `Sound`, and a `SoundGroup` with the settings its sounds share.
- **Sensible by default.** Variations never repeat in a row, a crowd of the same sound cannot pile up, and voices are pooled.
- **Explains itself.** A window shows why a sound was not heard.

## Installation

In the Package Manager choose **Add package from disk…** and select `package.json`, or add the repository through **Add package from git URL…**.

Declared for Unity 2022.3 and newer. Tested with Unity 6000.3.

## Quick start

1. Create a group with **Create > AudioSystem 2 > Sound Group**.
2. Drop audio clips onto it. Numbered clips such as `hit_01`, `hit_02` become one sound with variations.
3. Reference a sound and play it. The **+** button next to the field can also create the sound for you.

```csharp
using UnityEngine;
using Yasin.AudioSystem2;

public class Enemy : MonoBehaviour
{
    [SerializeField] private Sound hit;

    public void TakeDamage() => hit.Play(transform.position);
}
```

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

## Coming from AudioSystem

This is a new package with its own namespace and asset format. Both can be installed side by side; there is no automatic migration.

| AudioSystem | AudioSystem 2 |
|---|---|
| `AudioKey` | `Sound` |
| `Play(position)` | `Play(position)` |
| `PlayUI()` | `Play()` |
| `handle.Follow(target)` | `Play(target)` |
| `PlayMusic`, `StopMusic` | `Music.Play`, `Music.Stop` |
| `SetMasterVolume`, `SetSFXVolume`, `SetMusicVolume` | `AudioVolume.Master`, `Effects`, `Music` |

- There is no registry or catalog to maintain, and using one sound does not load the clips of all others.
- At the limit the newest sound plays and the oldest is cut off, not the other way around.
- Sounds become silent at their range.

## License

[MIT](LICENSE.md)
