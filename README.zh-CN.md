<p align="center"><a href="README.md">English</a> · <a href="README.tr.md">Türkçe</a> · <a href="README.de.md">Deutsch</a> · <b>中文</b></p>

<p align="center"><img src="assets/suzul.svg" width="84" alt=""></p>
<h1 align="center">Süzül</h1>
<p align="center"><b>开口一说，轻松滑翔。</b><br>免费的 Windows 桌面助手，说话、打字都能用。<br>它会打开程序、点击、输入文字，还会在屏幕上指给你看。</p>

<p align="center"><a href="https://github.com/mustafakayaci/suzul/releases/latest"><img src="docs/images/download.zh-CN.png" width="300" alt="下载 Windows 版"></a></p>

<p align="center">
  <a href="https://github.com/mustafakayaci/suzul/actions/workflows/build.yml"><img src="https://github.com/mustafakayaci/suzul/actions/workflows/build.yml/badge.svg" alt="构建状态"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/%E8%AE%B8%E5%8F%AF%E8%AF%81-%E9%9D%9E%E5%95%86%E4%B8%9A-0E5C57" alt="许可证：个人使用免费，PolyForm Noncommercial"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0E5C57" alt="Windows 10 和 11">
  <a href="SECURITY.md"><img src="https://img.shields.io/badge/%E9%81%A5%E6%B5%8B-%E6%97%A0-0E5C57" alt="没有遥测"></a>
</p>

<p align="center"><picture>
  <source media="(prefers-reduced-motion: reduce) and (prefers-color-scheme: dark)" srcset="docs/images/hero-dark.png">
  <source media="(prefers-reduced-motion: reduce)" srcset="docs/images/hero-light.png">
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/hero-dark.gif">
  <img src="docs/images/hero-light.gif" alt="有人用英语问显示缩放在哪里。Süzül 打开设置，画一个箭头指出位置，并在小卡片上回答。接着让它点击夜间模式：指针滑到开关上，屏幕变成暖色。">
</picture><br><sub>这不是录屏：画面由 Süzül 自己的绘图代码画成，等待时间按实测值。</sub></p>

*Süzül* 是土耳其语，意思是“滑翔”，读作 sü-zül，ü 和拼音里的 ü 一样。它会做的事，马上就做；其余的，它去问**你自己的 Claude 应用**，不需要 API 密钥。你也可以改用[你的 ChatGPT 套餐、你自己的密钥，或者你电脑上的模型](#选择大脑)。

## 先看一圈

图里是英文界面，换成中文，用起来一样。

<table>
<tr>
<td width="50%" valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/mouse-dark.png"><img src="docs/images/mouse.png" alt="鼠标指针滑向“保存”按钮"></picture><br><b>它会用鼠标。</b>说一句或打一句“点击保存”，真正的鼠标指针就滑过去点一下。</td>
<td width="50%" valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/card-dark.png"><img src="docs/images/card.png" alt="打开的窗口里，回答卡片显示在文字下方的空白处"></picture><br><b>哪里有空，就在哪里回答。</b>卡片会放在最不挡你做事的地方，过一会儿自己消失。</td>
</tr>
<tr>
<td valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/learn-dark.png"><img src="docs/images/learn.png" alt="卡片列出刚才演示的四个步骤，并问要起什么名字"></picture><br><b>看我做一遍，学会它。</b>你做一遍，起个名字。以后说名字就够了。</td>
<td valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/done-dark.png"><img src="docs/images/done.png" alt="卡片上写着：渲染完成了"></picture><br><b>做完了，它会告诉你。</b>下载、渲染、复制都行。没有确实的依据，它不会说“完成了”。</td>
</tr>
<tr>
<td valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/text-dark.png"><img src="docs/images/text.png" alt="海报上的文字被框了起来，卡片上是同样的文字"></picture><br><b>它能读图片里的文字。</b>照片、视频、屏幕上的任何地方都可以。由 Windows 在你的电脑上识别。</td>
<td valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/numbers-dark.png"><img src="docs/images/numbers.png" alt="绘图程序的按钮上标着数字"></picture><br><b>没有名字的按钮也能点。</b>先说“显示数字”，再说“点 5”。</td>
</tr>
</table>

**它会先问你。** 在按下发送、删除或付款的按钮之前，Süzül 要等你同意。按 <kbd>Esc</kbd>，什么都会停下。

<picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/ask-dark.png"><img src="docs/images/ask.png" alt="在邮件里点“发送”之前，Süzül 会先问一声。不回答，就什么都不做。"></picture>

**它有自己的个性。** 悬浮条上的小球会把 Süzül 正在做的事演给你看。形象有三种，也可以只留一个小球。新年前后，它会戴上帽子。

<img src="docs/images/characters.gif" alt="四种形象在打字、冲浪、查找、提问，还有开心的样子">

## 安装

<p align="center"><img src="docs/images/setup.gif" width="640" alt="安装窗口：选好语言，点“安装”，小球就把 Süzül 搬进来"></p>

1. 从 [Releases](https://github.com/mustafakayaci/suzul/releases/latest) 下载 **Suzul-Setup**。
2. 打开它，选择 **中文**，点 **安装**。不需要管理员权限。
3. Süzül 就在屏幕顶部。按 <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>空格</kbd> 打字，或者按 <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>S</kbd> 说话。

简单的指令马上就能用。要做别的事，就点悬浮条上的 **连接**，方法见[选择大脑](#选择大脑)。

**用 Mac？** 有适用于 macOS 14 及更新版本的试用版：[Mac 上的 Süzül](docs/mac.md)（英文）。

> [!NOTE]
> 这些文件没有数字签名，因为证书每年都要花钱。Windows 多半会提示“Windows 已保护你的电脑”。如果你信任这个来源，就点 **更多信息**，再点 **仍要运行**。想确认文件没有被人改过，可以和同一页面上的 `SHA256SUMS` 对比：
> `Get-FileHash .\Suzul-Setup-*.exe`

更新、卸载和不显示窗口的安装，见 [docs/SETUP.md](docs/SETUP.md)（英文）。

## 可以这样说

| 说一句或打一句 | 会发生什么 |
|---|---|
| “打开计算器”“声音小一点”“锁屏” | 马上就做，不用问 Claude |
| “45 乘以 12”“现在几点？”“电池还剩多少？” | 答案显示在卡片上 |
| “百度一下红烧肉的做法” | 打开百度的搜索结果。只说“搜索”时用必应 |
| “半小时后提醒我关火” | 到时间就告诉你，电脑重启过也一样 |
| “渲染完了就关闭 Premiere” | 隔一会儿看一眼，完成后再做 |
| “每天早上九点打开 Chrome” | 提前五秒告诉你，按 <kbd>Esc</kbd> 就不做了 |
| “把 Chrome 和 Word 并排” | 排好窗口，说“撤销”就放回去 |
| “打开我昨天下载的 PDF” | 找到文件；不止一个时，会问你要哪一个 |
| “把桌面上的图片移到旅行文件夹”“整理一下桌面” | 先列出要移动的文件并问你，再动手。说“把文件放回去”就恢复原样 |
| “粘贴我的签名” | 写上你保存过的文字 |

<details>
<summary><b>更多例子</b></summary>

| 说一句或打一句 | 会发生什么 |
|---|---|
| “当我说工作模式，就打开 Chrome 和 Spotify” | 以后说“工作模式”就够了 |
| “在记事本里写一段简短的感谢” | Claude 来想，Süzül 来写 |
| “告诉我显示缩放在哪里” | 打开设置，画个箭头指给你看 |
| 选中文字，说“把这段翻译成英文” | 用译文替换选中的文字 |
| “复制这张图片里的文字” | 把图片变成真正的文字 |
| “粘贴我之前复制的内容” | 记得你最近复制的 50 段文字，Süzül 关闭后就忘掉 |
| “分享命令周报” | 把教过的命令做成文件。对方添加之前能看到每一步 |
| 在 YouTube 里说“快进 10 秒”，在 Premiere 里说“在这里剪开” | 执行当前程序自己的指令。说“你在这里能做什么”，可以看到列表 |
| “开始听写” | 你说什么，就在光标处写什么 |
| “你做错了” | 忘掉学错的做法 |

</details>

## 选择大脑

Süzül 不会的事，由大脑来想。在你另选之前，它就是你的 Claude 应用。可以在 **设置 → Süzül 的大脑** 里选择。

<picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/brains-dark.png"><img src="docs/images/brains.png" alt="设置页面上的四种大脑：你的 Claude 应用、ChatGPT、你自己的密钥、你电脑上的模型"></picture>

| 大脑 | 怎么开始 | 费用 |
|---|---|---|
| **你的 Claude 应用**（默认） | 点悬浮条上的 **连接** | 计入你的 Claude 会员用量 |
| **ChatGPT** | 电脑上有 OpenAI 的 Codex 时，就用它的登录；没有的话，点 **Continue with ChatGPT** | 计入你的 ChatGPT 套餐用量。只有你允许，才会动用积分 |
| **你自己的密钥**：OpenAI、Anthropic、Gemini、OpenRouter | 粘贴密钥，点 **保存** | 按那家服务的价格。每天 200 次请求后 Süzül 会停下，这个数字可以改 |
| **你电脑上的模型** | 打开 Ollama 或 LM Studio，点 **查找** | 不花钱。速度取决于你的电脑 |

某个服务没有回应时，Süzül 会告诉你，绝不会自己换到另一个。你也可以直接说“换成 ChatGPT”“换成 Claude”，或者问“你用的是哪个大脑？”。

<details>
<summary><b>关于 Claude</b></summary>

点 **连接** 后，Claude 会打开，文字已经填在输入框里，由你来发送。这最后一下只能你自己按，因为 Claude 从不自动发送外部填入的文字。

想用一句话就连上，可以在 Claude 应用的 **Code** 标签页或 Claude Code 里安装插件：

```
/plugin marketplace add mustafakayaci/suzul
/plugin install suzul@suzul
```

然后说 **connect to Süzül**。准备好后，悬浮条上的圆点会变成实心。

大约五分钟没有指令，Claude 就会休息：连接还在，也不消耗会员用量。下一条指令会叫醒它，需要几秒钟。重新启动 Süzül，连接还在；关闭 Claude 或那个会话，连接就断开。

</details>

<details>
<summary><b>关于 ChatGPT</b></summary>

有两种方式，可以在设置的 **方式** 一栏里选。

- **通过 Codex。** Süzül 去问 OpenAI 自己的 Codex 程序，登录信息由 Codex 保管。电脑上有 Codex 时，就走这条路。没有的话，Süzül 不会替你下载，只会给出 [OpenAI 的安装页面](https://learn.chatgpt.com/docs/codex/cli)。它只启动带有 OpenAI 有效签名的 Codex，而 Codex 在这里能做的只有回答。用 API 密钥登录的 Codex 不会被使用，因为那样要另外花钱。**更快** 这个开关会消耗更多套餐用量，一开始是关闭的。套餐用完后，Süzül 会停下并告诉你；只有打开 **也使用我的积分**，才会动用积分。
- **直接连接。** Süzül 自己连接 OpenAI。OpenAI 说这种方式还是预览版，不一定对每种套餐、每个公司账号、每个国家或地区开放。

如果你的账号属于公司或学校，套餐能不能在这里用，由管理员决定。

</details>

## 六句话说清隐私

- **你的声音留在你的电脑上。** 它在那里变成文字，录音不会保留。
- **Süzül 本来就会的，不会发到任何地方。** 只有其余的指令会发给你选的大脑：你说的话、窗口标题和看得到的名称，其中的邮箱地址会先去掉。
- **窗口的图片**只有在大脑为了完成指令要求看的时候才会发送。
- **没有服务器，没有账号，没有遥测。** 第一次把你的话发给一个新的服务之前，Süzül 会说清是哪家公司，并等你同意。
- **每天查看一次有没有新版本**，只看它的 GitHub 页面。不会带上你的任何信息，也不会自动安装，可以关掉。
- **该避开的，它不看**：密码框、教它做事时打开的隐私窗口，以及你屏蔽的每一个程序。

完整的表格在 [SECURITY.md](SECURITY.md)（英文）。

## 有多快？

在一台 Windows 11 笔记本（i7-13620H）上测的，从下指令算到事情做完。

| 事情 | 时间 |
|---|---|
| Süzül 本来就会的 | 0.05-0.7 秒 |
| 以前做过的 | 大约 0.2 秒 |
| 新的事情，用 Claude Sonnet | 2.0-2.6 秒 |
| 大约十件新的事情，用 ChatGPT（通过 Codex） | 1.4-4.6 秒 |
| 需要看窗口图片的事情 | 10 秒以上 |

测的次数不多。Claude 和 ChatGPT 的速度每天不同，也和你的套餐有关。其他大脑还没有测过。

## 四种语言

Süzül 会说、也听得懂中文、英语、土耳其语和德语。安装时就可以选，以后也能在 **设置 → 常规** 里更改。

<picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/languages-dark.png"><img src="docs/images/languages.png" alt="同一条提醒，用英语、土耳其语、德语和中文各说一遍"></picture>

## 常见问题

<details>
<summary><b>没有 Claude 能用吗？</b></summary>

能。它自己会的事不需要任何大脑：程序、窗口、声音、文件、提醒、计算，还有你自己的指令。

</details>
<details>
<summary><b>它一直在听吗？</b></summary>

不会。按下 <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>S</kbd> 或点一下麦克风，它才开始听。如果想让它一直听，可以自己打开，也可以设成只有叫它的名字才回应。

</details>
<details>
<summary><b>它做错了怎么办？</b></summary>

按 <kbd>Esc</kbd> 让它停下；说“撤销”，能收回的就收回；说“你做错了”，它会忘掉学到的做法。

</details>
<details>
<summary><b>它总是听错一个名字。</b></summary>

告诉它“我说普瑞米尔，就是指 Premiere”。自带的语音模型比较小，速度快，但会漏词。可以在 **设置 → 语音** 里换一个更好的 Whisper 模型。

</details>
<details>
<summary><b>要花钱吗？</b></summary>

个人使用 Süzül 是免费的。大脑用的是你自己的套餐或密钥。

</details>
<details>
<summary><b>悬浮条能移动吗？</b></summary>

拖到你喜欢的地方就行，也可以在 **设置 → 常规** 里让它待在底部。

</details>
<details>
<summary><b>怎么卸载？</b></summary>

Windows 设置 → 应用 → Süzül → 卸载。它会问你要不要保留自己的设置，这些设置在 `%USERPROFILE%\.suzul` 里。

</details>

## 目前的不足

- **语音还没怎么请真人测试过。** 你的口音、房间和麦克风，都可能让结果和我们的不一样。
- **中文和德语是新加的。** 翻译和校对都是 AI 做的，还没有母语者看过，也还没有人每天用它们。指令通过了自动测试。如果有哪里读起来别扭，请告诉我们。听不懂的话会交给大脑。
- **Adobe 程序的指令** 用的是默认快捷键，还没有在真正的程序里试过。中文版里有几个指令要经过菜单，可能找不到，这时会去问大脑。如果你改过快捷键，请在 **设置 → 鼠标和速度** 里关闭这些指令。
- **API 密钥、你电脑上的模型和 ChatGPT 直接登录** 通过了自动测试，但还没有用真实账号跑过。通过 Codex 使用 ChatGPT，用一个 Business 账号试过。
- **大脑看不到实时画面。** 它们是一步一步看的，所以游戏、绘画和变化很快的画面会比较慢。
- **危险的按钮靠名称来识别。** 名称少见，或者只有一个图标时，可能会漏掉。重要的事，请在旁边看着。
- **以管理员身份运行的程序** 没法操作，Windows 不允许。
- **你教过的操作** 找不到需要的东西时，会停下来告诉你。它不知道浏览器当时打开的是哪个页面，所以演示时请从打开页面开始。
- **Süzül 关闭后** 会忘掉正在盯着的事。提醒和预定的指令会保留。电脑睡眠时错过的事不会补做，只会告诉你。
- **它是在 Windows 11 上做出来、用起来的。** Windows 10 应该也能用，但试得不多。

## 自己编译

只要有 Windows 就行：编译器是系统自带的，也不需要任何软件包。这行命令的第一部分会下载语音引擎（224 MB）。

```powershell
.\scripts\get-voice.ps1 -Download; .\build.ps1 -Tests; .\dist\Suzul.exe
```

## 参与进来

最有帮助的，是告诉我们 Süzül 听错了什么：[写下](https://github.com/mustafakayaci/suzul/issues/new/choose)你说了什么、结果发生了什么。用中文写就可以。

**加上你的语言！** 只有三个文本文件，不需要编程，[lang/README.md](lang/README.md) 里有说明。中文读起来不顺的地方，也欢迎直接改。其他的请从 [CONTRIBUTING.md](CONTRIBUTING.md) 开始。

## 许可证和名称

[PolyForm Noncommercial 1.0.0](LICENSE)：**个人使用免费，不得用于商业用途。** 你可以为了自己、学习和业余项目使用、阅读、修改和分享 Süzül，学校、公益组织和公共机构也可以用。不可以出售它，不可以把它放进要卖的东西里，也不可以用在企业的工作中。

别人做的部分保留各自的许可证。语音检测改编自 [Opensky](https://github.com/saadkamal/opensky)，语音转文字用的是 [whisper.cpp](https://github.com/ggml-org/whisper.cpp)。详见 [THIRD-PARTY.md](THIRD-PARTY.md)。

Süzül 不是 Anthropic、OpenAI、Google、OpenRouter、Adobe 或 Microsoft 的产品，这些公司也没有审核或推荐过它。Claude、ChatGPT、Gemini、Premiere、Windows 等名称归各自的所有者所有。
