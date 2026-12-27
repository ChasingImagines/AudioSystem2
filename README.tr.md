# AudioSystem 2

[English](README.md)

Unity için asset olarak sesler: alana sürükle, çal.

![Beş ses klibi bir ses grubuna bırakılınca varyasyonlarıyla footstep ve hit adında iki ses oluşuyor](Documentation~/images/create-sounds.gif)

Kod sesin **ne zaman ve nerede** çalacağını, asset ise **nasıl duyulacağını** söyler. Ses seviyesini değiştirmek, varyasyon eklemek ya da sesin daha uzaktan duyulmasını sağlamak için koda dokunulmaz.

- **Kurulum yok.** Kayıt listesi, metin kimlikleri, yönetici nesne ya da `Resources` klasörü gerekmez. Ses, sıradan bir asset referansıdır.
- **İki kavram.** `Sound` ve seslerin ortak ayarlarını tutan `SoundGroup`.
- **Varsayılanlar iş görür.** Aynı varyasyon üst üste çalmaz, aynı sesten onlarcası üst üste binmez, ses kaynakları havuzdan gelir.
- **Kendini açıklar.** Bir sesin neden duyulmadığını gösteren penceresi vardır.

## Kurulum

Package Manager'da **Add package from disk…** ile `package.json` dosyasını seçin ya da depoyu **Add package from git URL…** ile ekleyin.

Unity 2022.3 ve sonrası için tanımlıdır. Unity 6000.3 ile test edildi.

## Hızlı başlangıç

1. **Create > AudioSystem 2 > Sound Group** ile bir grup oluşturun.
2. Ses kliplerini üzerine bırakın. `hit_01`, `hit_02` gibi numaralı klipler, varyasyonları olan tek bir ses olur.
3. Sesi bir alana atayıp çalın. Alanın yanındaki **+** düğmesi de sizin için ses oluşturabilir.

```csharp
using UnityEngine;
using Yasin.AudioSystem2;

public class Enemy : MonoBehaviour
{
    [SerializeField] private Sound hit;

    public void TakeDamage() => hit.Play(transform.position);
}
```

## Ses çalma

| Çağrı | Nasıl duyulur |
|---|---|
| `sound.Play()` | Her yerden eşit: menüler, oyuncunun kendi geri bildirimleri |
| `sound.Play(position)` | Dünyadaki bir noktadan |
| `sound.Play(transform)` | Bir nesneden, onunla birlikte hareket ederek |

Hepsi bir `Playback` döndürür. Kısa seslerde yok sayabilirsiniz:

```csharp
Playback rain = rainLoop.Play();
rain.Stop(fade: 1f);

engine.Play(transform).SetPitch(1.2f).SetVolume(0.5f);
```

Ses bittikten sonra da `Playback` kullanmak güvenlidir; çağrılar hiçbir şey yapmaz.

Takip edilen nesne yok edilir ya da kapatılırsa döngüdeki ses kısılarak durur, diğer sesler olduğu yerde tamamlanır.

## Ses ayarları

Her sesin klipleri, ses seviyesi, pitch aralığı ve **Loop** ayarı vardır. Gerisi gruptan gelir ve ses isterse kendi değerini kullanır:

| Ayar | Varsayılan | Etkisi |
|---|---|---|
| Range | 30 m | Sesin tamamen kesildiği uzaklık |
| Cooldown | 0,05 sn | Aynı sesin yeniden başlayabilmesi için geçmesi gereken süre |
| Limit | 4 | Aynı sesten aynı anda kaç tane çalabileceği; bir fazlası en eskisini keser. 0 sınırsızdır |

Döngüler bilerek başlatılıp durdurulduğu için cooldown ve limit onlara uygulanmaz.

Grupta ayrıca ses seviyesi, isteğe bağlı Audio Mixer grubu ve **Play While Paused** bulunur.

## Müzik

```csharp
Music.Play(battleTheme);         // çalan parçadan 1 saniyede geçiş yapar
Music.Play(menuTheme, fade: 3f);
Music.Stop();
```

Aynı anda tek parça çalar ve sahne değişince devam eder. Çalan parçayı yeniden çalmak onu başa sarmaz. Birden çok klibi olan ses, rastgele sıralı bir çalma listesi olur.

## Ses seviyesi

0-1 arası slider'ları doğrudan bağlayın. Audio Mixer gerekmez.

```csharp
AudioVolume.Master = 0.8f;
AudioVolume.Effects = 0.5f;
AudioVolume.Music = 0f;
```

Değerler oturumlar arasında saklanmaz; diğer ayarlarınızla birlikte kaydedin.

## Duraklatma

Unity'nin kendi anahtarını kullanın:

```csharp
AudioListener.pause = true;
```

Efektler durur, sonra kaldığı yerden sürer. Müzik ve **Play While Paused** açık gruplar çalmaya devam eder; bu ayar menü sesleri içindir.

## Ses neden duyulmadı?

**Tools > AudioSystem 2 > Monitor**, oyun çalışırken o an çalanları ve son isteklerin her birine ne olduğunu listeler. Sorunlar turuncudur. Satıra tıklayınca sesin çalındığı nesne seçilir.

![Son sesler, atlananlar ve nedenleri görünecek şekilde filtreleniyor](Documentation~/images/monitor.gif)

**References**, açık olmayanlar da dahil kayıtlı sahneleri, prefab'ları ve asset'leri tarar. Seslerin nerede kullanıldığını, hangilerinin kullanılmadığını ve hangi dosyaların silinmiş seslere işaret ettiğini listeler.

## Toplu düzenleme ve yapay zekâ

Penceredeki **CSV** menüsü bütün sesleri tek tabloya aktarır ve geri alır; böylece birçok ses bir tabloda ya da yapay zekâyla tek seferde ayarlanır. İçe aktarma, değişiklikleri uygulamadan önce listeler, hiçbir sesi silmez ve bir satır bile hatalıysa hiçbir şeyi değiştirmez.

```csv
sound,clips,volume,pitch,loop,range
Combat/Hit,Assets/Audio/hit_01.wav|Assets/Audio/hit_02.wav,0.8,0.9-1.1,false,
Ambience/Rain,Assets/Audio/rain.wav,0.4,1,true,60
```

Boş `range`, `cooldown` ya da `limit`, grubun değerini kullanır. Excel'de dosyayı **Veri > Metinden/CSV'den** ile açıp bütün sütunları metin olarak alın; yoksa Excel değerlerin biçimini değiştirir.

`com.unity.pipeline` kuruluysa aynı işlemler komut satırından da yapılır:

```sh
unity command audiosystem export
unity command audiosystem import --file sounds.csv --dry-run true
unity command audiosystem monitor
```

[AGENTS.md](AGENTS.md) bunların tamamını yapay zekâ ajanlarına göre anlatır; ajanınızı o dosyaya yönlendirin.

## Sınırlamalar

- `AudioClip` çalar. Audio Random Container desteklenmez.
- Tek Audio Listener.
- Engel arkasında boğulma, uyarlanan müzik ve ritme eşitleme yoktur. Bunlar gerekiyorsa FMOD ya da Wwise kullanın.
- References için varsayılan *Force Text* asset biçimi gerekir.

## AudioSystem'den geçiş

Bu, kendi namespace'i ve asset biçimi olan yeni bir pakettir. İkisi yan yana kurulabilir; otomatik dönüştürme yoktur.

| AudioSystem | AudioSystem 2 |
|---|---|
| `AudioKey` | `Sound` |
| `Play(position)` | `Play(position)` |
| `PlayUI()` | `Play()` |
| `handle.Follow(target)` | `Play(target)` |
| `PlayMusic`, `StopMusic` | `Music.Play`, `Music.Stop` |
| `SetMasterVolume`, `SetSFXVolume`, `SetMusicVolume` | `AudioVolume.Master`, `Effects`, `Music` |

- Güncel tutulacak bir kayıt listesi ya da katalog yoktur; bir sesi kullanmak diğerlerinin kliplerini yüklemez.
- Sınıra ulaşılınca yeni ses çalar ve en eskisi kesilir; önceden yeni ses reddediliyordu.
- Sesler menzillerinin sonunda tamamen susar.

## Lisans

[MIT](LICENSE.md)
