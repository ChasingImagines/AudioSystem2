# AudioSystem 2 for AI agents

A `Sound` is a ScriptableObject inside a `SoundGroup` asset and is named `Group/Sound`, such as `Combat/Hit`. Code decides when and where it plays, the asset decides how it sounds. Do not edit those `.asset` files as text; use the commands or the C# API below.

## Commands

Requires the Unity CLI (`unity`), the package `com.unity.pipeline` 1.1.0 or newer in the project, and an Editor that has the project open.

```sh
unity command audiosystem <command> --project-path <project>
```

| Command | Arguments |
|---|---|
| `export` | `--search --output-path`; lists all sounds as CSV |
| `import` | `--csv` or `--file`, optional `--dry-run --folder`; creates, changes and renames sounds |
| `groups` | |
| `set_group` | `--group`, optional `--volume --range --cooldown --limit --play-while-paused --folder`; creates the group if needed |
| `delete` | `--sound`, then `--dry-run true` to see what uses it or `--confirm true` to delete |
| `assign` | `--sound --object --field`, and `--component` unless the object is a ScriptableObject. `--object` is a GameObject in an open scene, which is not saved, or the path of a prefab or ScriptableObject |
| `references` | `--sound`; searches saved files only |
| `monitor` | `--search`; what plays and what happened to recent sounds, play mode only. Use it first when a sound is not heard: it states the reason |
| `play` | `--sound`; play mode only |

A refused command exits with 2 and says how to correct the call.

## The table

```csv
sound,clips,volume,pitch,loop,range,cooldown,limit
Combat/Hit,Assets/Audio/hit_01.wav|Assets/Audio/hit_02.wav,0.8,0.9-1.1,false,,,
Ambience/Rain,Assets/Audio/rain.wav,0.4,1,true,60,,
```

- Only `sound` is required. Leave out columns you do not want to change.
- `clips` are asset paths separated by `|`. One is picked at random each time.
- `pitch` is one number or a range such as `0.9-1.1`.
- An empty `range`, `cooldown` or `limit` uses the value of the group. Prefer setting those on the group.
- To rename, export first, keep the `id` column and change the name.
- Sounds that are not listed are kept. Import never deletes a sound or moves it to another group.
- If any row is invalid, nothing changes and every problem is reported with its line number.

## Without the CLI

The same operations are public Editor API in `Yasin.AudioSystem2.Editor`: `SoundTable.Export` and `Import`, `SoundAutomation.Groups`, `SetGroup`, `Delete`, `Assign`, `FindReferences`, `Monitor` and `Play`. Invalid input throws `ArgumentException`.

## Writing game code

```csharp
[SerializeField] private Sound hit;
[SerializeField] private Sound engine;   // Loop is enabled in the asset

private Playback _engine;

private void OnEnable() => _engine = engine.Play(transform);   // follows the object
private void OnDisable() => _engine.Stop(fade: 0.2f);

public void TakeDamage() => hit.Play(transform.position);
```

- `Play()` is 2D, `Play(position)` and `Play(transform)` are 3D.
- Reference sounds through serialized fields. There is no lookup by name at runtime.
- Do not add an `AudioSource`, a pool, a cooldown or random clip selection; the package does that.
- Music: `Music.Play(sound, fade)` and `Music.Stop(fade)`.
- Sounds continue when the scene changes. `Sound.StopAll(fade)` ends all of them except music.
- Volumes from 0 to 1: `AudioVolume.Master`, `Effects`, `Music`. They are not saved.
- Pause with `AudioListener.pause`. Music and groups with *Play While Paused* continue.
- Playing an unassigned sound throws. If a sound is optional, check it for null first.

After adding a field, let Unity recompile before calling `assign`.
