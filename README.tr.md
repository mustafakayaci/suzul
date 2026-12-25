<p align="center"><a href="README.md">English</a> · <b>Türkçe</b> · <a href="README.de.md">Deutsch</a> · <a href="README.zh-CN.md">中文</a></p>

<p align="center"><img src="assets/suzul.svg" width="84" alt=""></p>
<h1 align="center">Süzül</h1>
<p align="center"><b>Bilgisayarına söyle, gerisi süzülsün.</b><br>Windows için ücretsiz, sesli ve yazılı bir masaüstü asistanı. Program açar, fareyle tıklar,<br>yazı yazar, ekranda sana yer gösterir.</p>

<p align="center"><a href="https://github.com/mustafakayaci/suzul/releases/latest"><img src="docs/images/download.tr.png" width="300" alt="Windows için indir"></a></p>

<p align="center">
  <a href="https://github.com/mustafakayaci/suzul/actions/workflows/build.yml"><img src="https://github.com/mustafakayaci/suzul/actions/workflows/build.yml/badge.svg" alt="Derleme"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/lisans-ticari%20de%C4%9Fil-0E5C57" alt="Lisans: kişisel kullanıma ücretsiz, PolyForm Noncommercial"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0E5C57" alt="Windows 10 ve 11">
  <a href="SECURITY.md"><img src="https://img.shields.io/badge/telemetri-yok-0E5C57" alt="Telemetri yok"></a>
</p>

<p align="center"><picture>
  <source media="(prefers-reduced-motion: reduce) and (prefers-color-scheme: dark)" srcset="docs/images/hero-dark.png">
  <source media="(prefers-reduced-motion: reduce)" srcset="docs/images/hero-light.png">
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/hero-dark.gif">
  <img src="docs/images/hero-light.gif" alt="Biri ekran ölçeğinin nerede olduğunu soruyor. Süzül ayarları açıyor, yerini okla gösteriyor ve küçük bir kutuda cevap veriyor. Sonra gece ışığına tıklaması isteniyor: imleç anahtara süzülüyor, ekranın rengi ısınıyor.">
</picture><br><sub>Ekran kaydı değil: Süzül'ün kendi çizim koduyla, ölçtüğümüz bekleme süreleriyle çizildi.</sub></p>

Bildiği işleri anında kendisi yapar, bilmediklerini **kendi Claude uygulamana** sorar. API anahtarı istemez. İstersen Claude yerine [ChatGPT planını, kendi anahtarını ya da bilgisayarındaki bir modeli](#süzülün-beyni) seçebilirsin.

## Kısa bir tur

Resimler İngilizce, Süzül Türkçe de konuşur.

<table>
<tr>
<td width="50%" valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/mouse-dark.png"><img src="docs/images/mouse.png" alt="Fare Kaydet düğmesine süzülüyor"></picture><br><b>Fareyi kullanır.</b> “Kaydet düğmesine bas” de ya da yaz. Gerçek fare düğmeye süzülür ve tıklar.</td>
<td width="50%" valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/card-dark.png"><img src="docs/images/card.png" alt="Açık bir pencerede, yazının altındaki boş yerde cevap kutusu"></picture><br><b>Boş yerde cevap verir.</b> Kutu, işini en az kapatan yerde açılır ve kendiliğinden gider.</td>
</tr>
<tr>
<td valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/learn-dark.png"><img src="docs/images/learn.png" alt="Kutu, gösterilen dört adımı sıralıyor ve adını soruyor"></picture><br><b>“Beni izle, öğren.”</b> İşi bir kez sen yaparsın, adını koyarsın. Sonra adını söyleyince aynısını o yapar.</td>
<td valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/done-dark.png"><img src="docs/images/done.png" alt="Kutuda render'ın bittiği yazıyor"></picture><br><b>Bitince haber verir.</b> İndirme, render, kopyalama. Emin değilse “bitti” demez.</td>
</tr>
<tr>
<td valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/text-dark.png"><img src="docs/images/text.png" alt="Bir afişteki yazının çevresinde çerçeve, kutuda aynı yazı"></picture><br><b>Resimdeki yazıyı okur.</b> Fotoğraf, video ya da ekrandaki herhangi bir şey. Windows bunu bilgisayarında okur.</td>
<td valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/numbers-dark.png"><img src="docs/images/numbers.png" alt="Bir çizim programının düğmelerinde numaralar"></picture><br><b>Adı olmayan düğmeye de basar.</b> “Numaraları göster”, sonra “5'e bas” de.</td>
</tr>
</table>

**Önce sana sorar.** Gönderme, silme, ödeme gibi düğmelere basmadan önce onayını ister. Bilgisayarı uyutmadan ve geri dönüşüm kutusunu boşaltmadan önce de sorar. <kbd>Esc</kbd> her şeyi durdurur.

<picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/ask-dark.png"><img src="docs/images/ask.png" alt="Süzül bir postada Gönder'e basmadan önce soruyor. Cevap gelmezse yapılmaz."></picture>

**Karakteri var.** Çubuktaki top, yaptığı işe göre laptop açar, büyüteç alır ya da sörf yapar. Üç karakterden birini ya da yalnızca topu ayarlardan seçersin. Yılbaşında şapka takar.

<img src="docs/images/characters.gif" alt="Dört karakter yazıyor, sörf yapıyor, arıyor, soruyor ve seviniyor">

## Kurulum

<p align="center"><img src="docs/images/setup.gif" width="640" alt="Kurulum penceresi: dilini seç, Kur de, top Süzül'ü taşıyıp yerleştirsin"></p>

1. [Releases](https://github.com/mustafakayaci/suzul/releases/latest) sayfasından **Suzul-Setup** dosyasını indir.
2. Aç, dilini seç, **Kur** de. Yönetici izni istemez.
3. Süzül ekranın üst ortasında durur. <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>Boşluk</kbd> ile yaz, <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>S</kbd> ile konuş.

Basit komutlar hemen çalışır. Gerisi için çubuktaki **Bağla** düğmesine bas, ayrıntısı [Süzül'ün beyni](#süzülün-beyni) bölümünde.

**Mac mi kullanıyorsun?** macOS 14 ve sonrası için bir deneme sürümü var: [Mac'te Süzül](docs/mac.tr.md).

> [!NOTE]
> Dosyalar imzalı değil, çünkü sertifika her yıl para tutuyor. Windows büyük ihtimalle “Windows bilgisayarınızı korudu” diyecek. Kaynağa güveniyorsan **Ek bilgi**, sonra **Yine de çalıştır** de. Dosyayı kimsenin değiştirmediğinden emin olmak için özetini aynı sayfadaki `SHA256SUMS` ile karşılaştırabilirsin:
> `Get-FileHash .\Suzul-Setup-*.exe`

Güncelleme, kaldırma ve penceresiz kurulum: [docs/SETUP.md](docs/SETUP.md) (İngilizce).

## Neler diyebilirsin?

| Söyle ya da yaz | Ne olur? |
|---|---|
| “Hesap makinesini aç”, “sesi biraz kıs”, “parlaklığı yüzde 40 yap”, “ekranı kilitle” | Anında yapılır, Claude'a gitmez |
| “45 ile 12'yi çarp”, “saat kaç?”, “pil yüzde kaç?” | Cevap ekranın önündeki kutuda çıkar |
| “Yarım saat sonra çayı kapatmamı hatırlat” | Zamanı gelince söyler, bilgisayar yeniden başlasa da |
| “İndirme bitince haber ver”, “render bitince Premiere'i kapat” | Arada bir bakar, bitince söyler ya da dediğini yapar |
| “Her sabah 9'da Chrome'u aç”, “10 dakika sonra sesi kıs” | Vakti gelince yapar. Beş saniye önce haber verir, <kbd>Esc</kbd> ile vazgeçersin |
| “Chrome ve Word'ü yan yana koy”, “bunu diğer ekrana taşı” | Pencereleri yerleştirir; “geri al” eski haline getirir |
| “Dün indirdiğim pdf'i aç” | Dosyayı bulur ve açar, birden çoksa sorar |
| “Masaüstündeki pdf'leri Faturalar klasörüne topla”, “masaüstünü düzenle” | Neyi taşıyacağını gösterir, önce sorar. “Dosyaları geri al” eski haline getirir |
| “İmzamı yapıştır”, “adresimi yaz” | Bir kez sakladığın metni yazar |
| “İş modu dediğimde Chrome ve Spotify'ı aç” | Öğrenir; sonra “iş modu” demen yeter |

<details>
<summary><b>Daha fazla örnek</b></summary>

| Söyle ya da yaz | Ne olur? |
|---|---|
| “Not Defteri'ne kısa bir teşekkür mesajı yaz” | Claude planlar, Süzül yazar |
| “Ekran ölçeği nerede, göster” | Ayarı açar, üzerine ok çizip yazar |
| “Bana ışık hızını anlat” | Claude cevaplar, kutu işini kapatmayan bir yerde açılır |
| Bir yazıyı seç, “bunu İngilizceye çevir” | Çevirisini seçtiğin yazının yerine koyar |
| “Şu resimdeki yazıyı kopyala” | Resimdeki, videodaki ya da ekrandaki yazıyı metne çevirir |
| “Ondan önceki kopyaladığımı yapıştır” | Kopyaladığın son 50 yazıyı Süzül kapanana kadar aklında tutar |
| “Rapor hazırla işini paylaş” | Öğrettiğin işi dosya yapar. Arkadaşın eklemeden önce bütün adımlarını görür |
| Premiere'de “buradan kes”, Photoshop'ta “arka planı sil”, YouTube'da “10 saniye ileri” | Açık programın kendi komutunu verir. “Bu programda neler yapabilirsin” dersen listesini gösterir |
| “Dikte başlat” | Konuştuğunu imlecin olduğu yere yazar |
| “Yanlış yaptın” | Öğrendiği yanlış işi unutur |
| “Bundan sonra 'prömiyer' deyince Premiere anla” | Yanlış duyduğu kelimenin doğrusunu öğrenir |

</details>

## Süzül'ün beyni

Bilmediği işleri kimin düşüneceğini **Ayarlar → Süzül'ün beyni** sayfasından seçersin. Sen seçmedikçe hep Claude'dur.

<picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/brains-dark.png"><img src="docs/images/brains.png" alt="Ayarlarda dört beyin: Claude uygulaman, ChatGPT, kendi anahtarın, bilgisayarındaki model"></picture>

| Beyin | Nasıl başlarsın? | Ne tutar? |
|---|---|---|
| **Claude uygulaman** (varsayılan) | Çubuktaki **Bağla** düğmesi | Claude planının limitinden düşer |
| **ChatGPT** | OpenAI'nin Codex'i bilgisayarındaysa onun girişi kullanılır, yoksa **Continue with ChatGPT** düğmesi | ChatGPT planından düşer. Kredine yalnızca izin verirsen dokunur |
| **Kendi API anahtarın**: OpenAI, Anthropic, Gemini ya da OpenRouter | Anahtarını yapıştır, **Kaydet** de | O hizmetin kendi ücreti. Süzül günde 200 istekten sonra durur, sayıyı değiştirebilirsin |
| **Bilgisayarındaki model** | Ollama ya da LM Studio açıkken **Ara** de | Para tutmaz. Hızı bilgisayarına bağlıdır, Süzül model indirmez |

- İlk kullanımda Süzül sözlerinin hangi şirkete gideceğini söyler. Sen onaylamadan hiçbir şey göndermez.
- Bir hizmet cevap vermezse Süzül başka birine kendiliğinden geçmez, sana söyler.
- “Hangi beyni kullanıyorsun?”, “ChatGPT'ye geç”, “Claude'a geç” ya da “beynini değiştir” diyebilirsin. Sözle yalnızca daha önce onayladığın ve hazır olan bir beyne geçer; ücretliyse her seferinde sorar.

<details>
<summary><b>Claude hakkında daha fazlası</b></summary>

**Bağla** düğmesine basınca Claude açılır, gereken metin kutuda hazır durur; sen gönderirsin. Bu son dokunuş sana kalır, çünkü Claude dışarıdan gelen bir metni kendiliğinden göndermez.

Bunu bir cümleye indirmek istersen, Claude uygulamasındaki **Code** sekmesinde ya da Claude Code'da eklentiyi kur:

```
/plugin marketplace add mustafakayaci/suzul
/plugin install suzul@suzul
```

Sonra sohbete **“Süzül'e bağlan”** yaz. Çubuktaki nokta dolunca hazır.

Beş dakika kadar komut vermezsen Claude uyur: bağlantı sürer, planından bir şey harcanmaz. Sonraki komutun onu uyandırır, bu birkaç saniye sürer. Süzül'ü yeniden başlatman bağlantıyı koparmaz. Claude'u ya da o oturumu kapatırsan bağlantı biter. Claude bağlı değilken de Süzül kendi bildiği işleri yapmaya devam eder.

</details>

<details>
<summary><b>ChatGPT hakkında daha fazlası</b></summary>

İki yol var, ayarlardaki **Yol** satırından seçilir.

- **Codex ile.** Süzül soruyu OpenAI'nin kendi Codex programına sorar, girişi Codex tutar. Codex bilgisayarındaysa Süzül bu yolu seçer. Yoksa indirmez, OpenAI'nin [kurulum sayfasını](https://learn.chatgpt.com/docs/codex/cli) gösterir. Yalnızca OpenAI'nin geçerli imzasını taşıyan bir Codex'i çalıştırır; Codex burada soru cevaplamaktan başka bir şey yapamaz. API anahtarıyla giriş yapmış bir Codex kullanılmaz, çünkü o ayrıca para tutar. **Daha hızlı** anahtarı planından daha çok harcar ve kapalı gelir. Planındaki hak bitince Süzül durur ve söyler; ChatGPT kredine yalnızca **Kredimi de kullan** anahtarını açarsan dokunur.
- **Doğrudan.** Süzül OpenAI'ye kendisi bağlanır. OpenAI bunu henüz ön izleme olarak sunuyor: her planda, şirket hesabında ve ülkede açık olmayabilir.

Hesabın bir şirketin ya da okulunsa, planın burada kullanılıp kullanılamayacağına hesabın yöneticisi karar verir.

</details>

## Altı satırda gizlilik

- **Sesin bilgisayarında kalır.** Orada yazıya çevrilir, kaydı tutulmaz.
- **Süzül'ün bildiği işler hiçbir yere gitmez.** Yalnızca öbür komutlar seçtiğin beyne gider: sözlerin, pencerenin başlığı ve görünen adlar. E-posta adresleri çıkarılır.
- **Pencerenin resmi** yalnızca beyin, komutunu bitirmek için isterse gider.
- **Sunucu, hesap ve telemetri yok.** Yeni bir hizmete ilk sözün gitmeden önce Süzül şirketin adını söyler ve onayını bekler.
- **Günde bir kez yeni sürüm var mı diye** GitHub sayfasına bakar. Seninle ilgili bir şey gitmez, kendiliğinden bir şey kurulmaz, istersen kapatırsın.
- **Bakmadığı yerler var:** şifre kutuları, işi öğretirken açık olan gizli tarayıcı pencereleri ve engellediğin programlar.

Tablonun tamamı [SECURITY.md](SECURITY.md) dosyasında (İngilizce).

## Ne kadar hızlı?

Bir Windows 11 dizüstünde (i7-13620H) ölçtüm. Süre, komutun verilmesinden işin bitmesine kadar.

| İş | Süre |
|---|---|
| Süzül'ün kendi bildiği işler | 0,05-0,7 sn |
| Daha önce yapılmış bir iş | yaklaşık 0,2 sn |
| Yeni bir iş, Claude Sonnet ile | 2,0-2,6 sn |
| On kadar yeni iş, Codex üzerinden ChatGPT ile | 1,4-4,6 sn |
| Pencerenin resmine bakılması gereken işler | 10 sn ve üstü |

Bunlar az sayıda denemenin sonucu. Claude'un ve ChatGPT'nin hızı güne ve planına göre değişir. Öbür beyinlerin hızını henüz ölçmedim.

## Dört dil

Süzül İngilizce, Türkçe, Almanca ve Çince konuşur ve anlar. Dilini kurarken ya da sonradan **Ayarlar → Genel** bölümünden seçersin. Cevapların sesli okunması için Windows'ta o dilin sesi kurulu olmalı.

<picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/languages-dark.png"><img src="docs/images/languages.png" alt="Aynı hatırlatma İngilizce, Türkçe, Almanca ve Çince"></picture>

## Sorular

<details>
<summary><b>Claude olmadan çalışır mı?</b></summary>

Evet. Kendi bildiği her şey beyinsiz de çalışır: programlar, pencereler, ses, dosyalar, hatırlatmalar, hesap, kendi öğrettiğin komutlar.

</details>
<details>
<summary><b>Hep dinliyor mu?</b></summary>

Hayır. <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>S</kbd> dediğinde ya da mikrofona bastığında dinler. İstersen sürekli dinlemesini, hatta yalnızca adını duyunca tepki vermesini açabilirsin.

</details>
<details>
<summary><b>Yanlış bir şey yaparsa?</b></summary>

<kbd>Esc</kbd> durdurur, “geri al” alınabileni geri alır, “yanlış yaptın” öğrendiği yanlışı unutturur.

</details>
<details>
<summary><b>Bir adı yanlış duyuyor.</b></summary>

Birlikte gelen küçük ses modeli hızlıdır ama Türkçede kelime kaçırabilir. Süzül bilinen komutları düzeltir, kalanını Claude yorumlar. Daha isabetli bir Whisper modelin varsa **Ayarlar → Ses** bölümünden seçebilirsin.

</details>
<details>
<summary><b>Ne tutar?</b></summary>

Süzül kişisel kullanıma ücretsiz. Beyin, kendi planından ya da anahtarından düşer.

</details>
<details>
<summary><b>Çubuğun yerini değiştirebilir miyim?</b></summary>

Sürükleyip istediğin yere koy ya da **Ayarlar → Genel** bölümünden alta al.

</details>
<details>
<summary><b>Nasıl kaldırırım?</b></summary>

Windows Ayarları → Uygulamalar → Süzül → Kaldır. Kendi ayarların kalsın mı diye sorar. Onlar `%USERPROFILE%\.suzul` klasöründe durur.

</details>

## Bilinen sınırlar

- **Ses gerçek insanlarla çok az denendi.** Senin sesinde, odanda ve mikrofonunda sonuç başka olabilir.
- **Almanca ve Çince yeni.** Çeviriyi de kontrolünü de yapay zekâ yaptı; ana dili Almanca ya da Çince olan biri henüz okumadı, kimse de her gün kullanmadı. Komutlar otomatik testlerden geçti. Kulağa ters gelen bir şey olursa haber ver. Tanımadığı cümle beyne gider.
- **Adobe komutları** programların varsayılan kısayollarını kullanır ve gerçek programlarda henüz denenmedi. Kısayollarını değiştirdiysen bunları **Ayarlar → Fare ve hız** bölümünden kapat.
- **API anahtarları, bilgisayardaki model ve ChatGPT'ye doğrudan giriş** otomatik testlerden geçti ama gerçek hesaplarla henüz çalıştırılmadı. ChatGPT'yi Codex üzerinden bir Business hesabıyla denedim. Bir sorun görürsen haber ver.
- **Beyinlere canlı görüntü gitmez**, ekrana adım adım bakarlar. Hızlı değişen ekranlarda, oyunlarda ve çizimde yavaştır.
- **Tehlikeli düğmeleri adından tanır.** Adı alışılmadık ya da yalnız simgeden oluşan bir düğmeyi kaçırabilir. Önemli işlerde yanında ol.
- **Yönetici olarak açılmış programlara** Windows izin vermez.
- **Gösterdiğin bir işi yaparken** aradığını bulamazsa durur ve söyler. Tarayıcıda hangi sayfanın açık olduğunu bilmez; o yüzden işe sayfayı açarak başla.
- **Süzül kapanınca** izlediği işleri unutur; hatırlatmalar ve saatli komutlar kalır. Bilgisayar uyurken ya da kapalıyken vakti geçen komut yapılmaz, yalnızca söylenir.
- **Windows 11'de yapıldı ve kullanıldı.** Windows 10'da çalışması gerekir ama pek denenmedi.

## Kaynaktan derleme

Windows dışında bir şey gerekmez. Derleyici Windows'un içindedir, paket yoktur. Satırın ilk parçası ses motorunu indirir (224 MB).

```powershell
.\scripts\get-voice.ps1 -Download; .\build.ps1 -Tests; .\dist\Suzul.exe
```

## Katkı

En çok işe yarayan şey, Süzül'ün yanlış anladığı bir cümle: ne dedin, ne oldu, [bize yaz](https://github.com/mustafakayaci/suzul/issues/new/choose).

**Kendi dilini ekle!** Üç metin dosyası, programlama gerekmez: [lang/README.md](lang/README.md). Gerisi için [CONTRIBUTING.md](CONTRIBUTING.md) (ikisi de İngilizce).

## Lisans ve adlar

[PolyForm Noncommercial 1.0.0](LICENSE): **kişisel kullanıma ücretsiz, ticari kullanım yasak.** Süzül'ü kendin için, öğrenmek için ve hobi projelerinde kullanabilir, okuyabilir, değiştirebilir ve paylaşabilirsin; okullar, dernekler ve kamu kurumları da kullanabilir. Satamaz, sattığın bir şeyin içine koyamaz, bir işletmenin işinde kullanamazsın.

Başkalarının yaptığı parçalar kendi lisanslarıyla kalır. Ses algılama [Opensky](https://github.com/saadkamal/opensky)'dan uyarlandı ve [whisper.cpp](https://github.com/ggml-org/whisper.cpp) ile çalışır. Ayrıntılar: [THIRD-PARTY.md](THIRD-PARTY.md).

Süzül; Anthropic, OpenAI, Google, OpenRouter, Adobe ya da Microsoft'un ürünü değildir, hiçbiri onu denetlemedi ya da önermedi. Claude, ChatGPT, Gemini, Premiere, Windows ve öbür adlar sahiplerinindir.
