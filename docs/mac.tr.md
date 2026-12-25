# Mac'te Süzül

**Bu bir deneme sürümü.** Buluttaki Mac'lerde derlenip deneniyor, ama henüz kimse kendi Mac'inde her gün kullanmadı. Bir terslik görürsen [bize yaz](https://github.com/mustafakayaci/suzul/issues).

macOS 14 ya da daha yenisi gerekir. Apple işlemcili ve Intel işlemcili Mac'ler için ayrı indirme var.

## Kurulum

1. [Sürümler](https://github.com/mustafakayaci/suzul/releases) sayfasından Mac'ine uygun dosyayı indir, aç ve **Suzul**'u **Uygulamalar**'a sürükle.
2. Aç. macOS geliştiriciyi tanımadığını söyler, çünkü Süzül Apple'a kayıtlı değil (yılda 99 dolar). **Bitti**'ye bas, **Sistem Ayarları > Gizlilik ve Güvenlik** sayfasını aç, aşağı in ve **Yine de Aç**'a bas. Bunu bir kez yaparsın.
3. Bir pencere üç izin ister. Her biri için macOS bir sayfa açar, orada Süzül'ün anahtarını açarsın:

| İzin | Ne için |
|---|---|
| Erişilebilirlik | Gerekli. Süzül düğmeleri bununla bulur, tıklar ve yazar. |
| Ekran kaydı | Bir pencerenin resmindeki yazıyı okumak için. Süzül yeniden açılınca başlar. Hiçbir şey kaydedilmez. |
| Mikrofon | Yalnızca konuşarak komut vermek istersen. |

Süzül menü çubuğunda durur, Dock'ta simgesi yoktur. <kbd>⌃</kbd><kbd>⌥</kbd><kbd>Boşluk</kbd> ile yaz, <kbd>⌃</kbd><kbd>⌥</kbd><kbd>S</kbd> ile konuş. Bunlardan birini macOS kullanıyorsa Süzül başkasını alır ve çubukta gösterir.

## Farklı olanlar

- Kısayollar Mac'inkilerdir. “Kontrol S'ye bas” demen de, Windows'tan gelen bir işteki `ctrl+s` de <kbd>⌘</kbd><kbd>S</kbd> olur.
- Öndeki programın menü çubuğuna hep ulaşır: “Dosya, Dışa Aktar” her programda çalışır.
- “Not Defteri'ni aç” deyince TextEdit, “dosya gezginini aç” deyince Finder açılır. Windows ayarlarının adları Sistem Ayarları'ndaki aynı sayfaya götürür.

## Eksik olanlar

- “Beni izle, öğren”. Sözle öğretilen işler (“iş modu dediğimde Chrome ve Spotify'ı aç”) çalışır.
- Bir pencereyi hep üstte tutmak. macOS buna izin vermez.
- Codex üzerinden ChatGPT ile giriş. Claude uygulaman, kendi anahtarın ve Mac'indeki bir model çalışan yollardır.

## Kaldırma

Süzül'den menü çubuğundaki simgesinden çık, sonra **Suzul**'u Çöp Sepeti'ne at. Ayarların ve kayıtlı komutların, ana klasöründeki `.suzul` klasöründedir.
