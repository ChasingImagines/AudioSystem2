# AudioSystem 2

[English](README.md)

Unity oyunları için ses ve müzik. Sesi bir kez asset olarak hazırlayın, Inspector'dan seçin, tek satırla çalın.

![Player bileşeninin iki alanına listeden ve arayarak Combat/Hit ve Player/Footstep sesleri seçiliyor](Documentation~/images/select-sound.gif)

## Nedir?

Unity'de bir ses genellikle onu çalan her script'in içinde klipler, ses seviyesi ve rastgele seçim kodu olarak dağılır. Sesi ayarlamak için bu yerlerin hepsini bulmak gerekir. Burada script yalnızca **ne zaman ve nerede** der, **nasıl duyulacağına** asset karar verir:

```csharp
// Paket olmadan, her script'te
[SerializeField] private AudioClip[] hitClips;
[SerializeField] private float hitVolume = 0.8f;
AudioSource.PlayClipAtPoint(hitClips[Random.Range(0, hitClips.Length)], transform.position, hitVolume);

// Paketle
[SerializeField] private Sound hit;
hit.Play(transform.position);
```

Bilmeniz gereken yalnızca iki şey var:

- **Sound**, duyduğunuz tek bir sestir, örneğin `Hit`. Kliplerini, ses seviyesini, pitch değerini ve döngü olup olmadığını tutar.
- **Sound Group**, `Combat` gibi ilgili sesleri ve ortak ayarlarını içeren asset'tir.

Gerisini paket halleder: ses kaynaklarını yeniden kullanır, aynı varyasyonu üst üste çalmaz, kalabalık bir düşman grubunun aynı sesi yirmi kez birden çalmasını önler ve [bir sesin neden duyulmadığını](#ses-neden-duyulmadı) gösterir. Sahneye koyulacak bir yönetici nesne ya da seslerin kaydedileceği bir liste yoktur.

## Kurulum

Package Manager'da **Add package from git URL…** seçip şunu girin:

```
https://github.com/ChasingImagines/AudioSystem2.git#1.1.0
```

Unity 2022.3 ve sonrası için tanımlıdır. Unity 6000.3 ile test edildi.

## Nasıl kullanılır?

**1. Sesleri oluşturun.** **Create > AudioSystem 2 > Sound Group** ile bir grup oluşturup ses kliplerini üzerine bırakın. `hit_01`, `hit_02` gibi numaralı klipler, varyasyonları olan tek bir ses olur.

![Beş ses klibi bir ses grubuna bırakılınca varyasyonlarıyla footstep ve hit adında iki ses oluşuyor](Documentation~/images/create-sounds.gif)

**2. Kodda alan açıp sesi çalın.**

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

**3. Sesi Inspector'dan seçin.** Alana tıklayıp listeden seçin ya da yazarak arayın; en üstteki GIF bunu gösterir. Yanındaki düğmeler sesi dinletir (**▶**), asset'ini gösterir (**⊙**) ve yeni ses oluşturur (**+**). Alana ses klibi de bırakabilirsiniz.

**4. İstediğiniz zaman ayarlayın.** Grubu seçip ses seviyesini, menzili ya da klipleri değiştirin. Kod değişmez, oyun çalışırken de ayarlanabilir.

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

Sesler sahne değişince kesilmez. Örneğin ana menüye dönerken hepsini susturmak için:

```csharp
Sound.StopAll();          // müzik dışında her şey
Sound.StopAll(fade: 1f);
```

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

## İlk AudioSystem'den farkları

Bu, [AudioSystem](https://github.com/ChasingImagines/AudioSystem) paketinin kendi namespace'i ve asset biçimiyle baştan yazılmış halidir. İkisi yan yana kurulabilir; otomatik dönüştürme yoktur.

| | AudioSystem | AudioSystem 2 |
|---|---|---|
| Ses nedir? | Katalogdaki bir kayıt, `AudioKey` ile bulunur | Doğrudan referans verilen bir asset |
| Proje kurulumu | Bütün katalogları listeleyen, baştan yüklenen bir registry | Yok |
| Yüklenen klipler | Açılışta bütün seslerinki | Yalnızca referans verilen seslerinki |
| Varyasyon | Audio Random Container (Unity 6) | Sesin içinde birden çok klip, üst üste aynısı çalmaz |
| Ortak ayarlar | Yalnızca mixer grubu | Grupta; ses yalnızca farklı olanı değiştirir |
| Uzaklık | Azalır ama tamamen susmaz | Menzilin sonunda susar |
| Sınıra ulaşınca | Yeni ses reddedilir | Yeni ses çalar, en eskisi kesilir |
| Takip edilen nesne yok olunca | Döngü çalmayı sürdürür | Döngü kısılarak durur |
| Ses seviyesi ayarları | Audio Mixer gerektirir | Mixer olmadan çalışır |
| Sorun bulma | – | Sesin neden duyulmadığını yazan pencere |
| Toplu düzenleme | – | CSV ve komut satırı |

Yalnızca ilk sürümde olanlar: Audio Random Container, tek bir sesi duraklatma ve asset'i olmayan bir klibi müzik olarak çalma.

### Kodda

| AudioSystem | AudioSystem 2 |
|---|---|
| `AudioKey` | `Sound` |
| `Play(position)` | `Play(position)` |
| `PlayUI()` | `Play()` |
| `handle.Follow(target)` | `Play(target)` |
| `PlayMusic`, `StopMusic` | `Music.Play`, `Music.Stop` |
| `StopAllSounds()` | `Sound.StopAll()` |
| `SetMasterVolume`, `SetSFXVolume`, `SetMusicVolume` | `AudioVolume.Master`, `Effects`, `Music` |

### Performans

| | AudioSystem | AudioSystem 2 |
|---|---|---|
| Ses başlatma | 9,3 µs | 4,6 µs |
| Cooldown nedeniyle reddedilen istek | 0,65 µs | 0,11 µs |
| Çalan bir sesin güncellenmesi, kare başına | 0,06 µs | 0,25 µs |
| Ses başına ayrılan bellek | 0 | 0 |
| Projede 100 klip varken ve 3'ü kullanılırken açılışta yüklenen `AudioClip` | 100 | 3 |

Güncelleme daha pahalıdır, çünkü ses seviyeleri, geçişler ve ayarlar her karede uygulanır; ses çalarken ayar yapabilmenizi sağlayan da budur. 24 ses çalarken kare başına yaklaşık 0,006 ms tutar.

Linux build, Mono, Unity 6000.3, Ryzen 5 4600H, aynı anda 24 ses, projede 100 ses. Medyan değerler, üç çalıştırmanın ortalaması.

## Lisans

[MIT](LICENSE.md)
