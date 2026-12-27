# ChronoClash 自有文案的简体中文本地化

ChronoClash 新增的界面和卡牌文字不再只有英文和西语。客户端语言为 `zhCN` 时，插件自有文案从
[`data/localization/zhCN.json`](../data/localization/zhCN.json) 读取简体中文；原版客户端提供的卡牌、英雄、
关键词解释和系统菜单仍由客户端显示官方中文，[`facts/`](../facts/README.md) 里的卡牌数据没有改动。

## 行为

- 语言来自客户端实际语言（`LocalNativeText.ClientLocale()`）。启动加载屏在客户端语言初始化前显示，读取下次启动要用的
  `[Display] Language`；玩家自定义的 `lines.txt` 原样显示，不翻译。
- 桌面启动器按 Windows 的简体中文显示语言（`navigator.language` 以 `zh` 开头且不是繁体区域）显示中文；英语、西语和其他语言仍显示原英文页面。启动器是纯静态页面，不读取插件的 `zhCN.json`。
- 只对 `zhCN` 使用中文资源。英文、`esES`、`esMX` 继续使用各界面原有的英文/西语代码文案，所以这些语言保持原样。
  `zhTW` 和其他未翻译语言回退英文；官方 `zhTW` 卡牌和界面不受影响。
- `PluginText.Get(locale, key, english, args...)` 是只有英文回退时用的查询；`PluginText.Pick(locale, key, english, spanish, args...)`
  是原有英/西双语文案的查询。两者都在选定语言后替换 `{0}`、`{1}` 等参数，不调用 `string.Format`，所以文本中的卡牌
  标记或一个坏占位符不会让 UI 抛异常。
- 资源缺失、格式错误或缺少一个键时显示英文回退，并在资源本身加载失败时记录一次 `LOCALIZATION` 警告。测试用的
  `PluginText.Open`/`Reset` 只用于将资源定位到仓库或隔离用例。
- 保存数据里的 ID 不翻译：词缀、提示、挑战、奖励、地图节点、卡牌 ID、存档键和测试控制 ID 保持原样。只翻译显示文案。

## 文案位置

| 内容 | 唯一来源 |
|---|---|
| 运行界面、按钮、价格、提示、通知、选项标签 | [`zhCN.json`](../data/localization/zhCN.json)，按 `run.*`、`tip.*`、`option.*` 等语义键命名 |
| 地图与对局内的套牌/对手追踪器、统计列、未知牌与留牌提示 | `zhCN.json` 的 `tracker.*`；卡牌名用客户端本地化名称，客户端不可用时回退英文名 |
| 词缀名称、普通/`+` 描述、数值描述、流派标签 | `zhCN.json` 的 `affix.*` 和 `archetype.*`；代码保留英文/西语原文和拼装规则 |
| 时空、同伴、增援和自创英雄技能的名称、卡面文字 | `zhCN.json` 的 `card.<卡牌ID>.name` / `.text`；`NativeChronos` 集中写入卡牌覆盖表 |
| 重做的遗物、被动宝藏、Boss 卡面 | [`remix/treasures/remix-treasures.json`](../remix/treasures/remix-treasures.json) 的 `text`（及 `relics.title`）中的 `zhCN`；[`data/runs/loot-v1.json`](../data/runs/loot-v1.json) 由它同步生成 |
| 桌面启动器（模式、新闻、状态、按钮） | [`remix/launcher/index.html`](../remix/launcher/index.html) 内嵌的 `ZU` 词典；`navigator.language` 为简体中文时启用，英文页面是唯一回退。安装后需同时更新 `launcher/` 与 `app/media/launcher/` 的 `index.html` |

卡牌模板中的 `{k:190}`、`{k:217}`、`{k:218}` 等标记是客户端的“关键词标签”占位符，由客户端按自己的语言解析成
本地化关键词名（如嘲讽、亡语、战吼），不要在 `zhCN` 文案里手写成英文关键词名。`<b>`、`<i>`、`<color=…>`、`$N`、`#N`、
`[x]` 和换行要保留；中文使用全角标点。确认数值和条件没有在翻译时增减。

### 修改遗物/Boss 卡面

1. 改 `remix/treasures/remix-treasures.json` 对应条目的 `text.zhCN`（遗物还要改 `title.zhCN`）。
2. 在仓库根目录用现有 `remix/tools/extra_passives.py` 的 `apply_relic_faces` / `apply_boss_faces` 同步
   `data/runs/loot-v1.json`，不要把译文只写进生成快照。
3. `python tests/run.py --suite localization` 会检查源文件、快照、译文键和卡牌覆盖是否一致。

### 增加或修改插件自有文案

为新的文案在 `zhCN.json` 加语义键，并让调用方通过 `PluginText.Get` / `PluginText.Pick` 查询，保留英文（和西语）
原文作为非中文回退。不要把中文直接硬编码到界面方法里，也不要翻日志、`Config.Bind` 的说明或测试控制 ID。

## 术语

- 原版关键词、卡牌、职业、英雄和随从类型用官方 `zhCN` 中文名；卡面里优先用 `{k:TAG}`，由客户端提供。
- 自创系统的固定译名：`affix` 词缀、`relic` 遗物、`treasure` 宝藏、`anomaly` 异变、`Ascension` 升阶、
  `Companion` 同伴、`Reinforcement` 增援、`Chrono Event` 时空事件、`Smithy` 铁匠铺、`Camp` 营地、
  `Forbidden library` 禁忌图书馆、`Sanctuary` 圣所。新增术语先补充本节。
- 中文语句里的数字参数由模板代入；增加/修改参数时同时检查 `enUS` 回退模板和 `zhCN` 的占位符编号。

## 验证

不需要客户端的检查：

```text
python tests/run.py --suite localization --suite native-bindings-logic --suite remix-variant
```

- `localization`：JSON 无重复键/空值、只允许数字占位符和客户端关键词标记、直接引用的键存在、每个已发货卡面都有
  `zhCN`、生成快照与源数据一致、引擎里的时空/同伴/增援卡牌 ID 都有中文名称和文本。
- `native-bindings-logic`：`PluginText` 加载、回退、参数替换和错误资源处理；每个词缀的中文名、普通/`+` 面板、叠加数字；
  每个流派标签；地图、商店、事件、挑战、提示、探索界面的中文输出；英文/西语回归断言。
- `remix-variant`：每个已发货遗物/Boss 卡面都有 `zhCN`，所翻译的字段在变体里存在。

完整验证见 [TESTING.md](TESTING.md)。实机检查需要本机客户端和 `references/`（见 [BUILDING.md](BUILDING.md)）：
在中文客户端依次检查加载屏、选英雄/升阶、地图提示、选牌和词缀牌、商店/实验室/事件/铁匠铺/营地、暂停/放弃/复活、
伙伴/增援/时空事件卡牌和结算弹窗。检查 16:9 和超宽屏上的缺字、截断、按钮文字溢出和弹窗换行；再切英文、西语确认原
布局未被中文分支影响。不要把客户端文件、截图或游戏素材提交到仓库。
