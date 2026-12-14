# GP Tuner (Charge Blade) — 盾斧 GP 窗口调节器

《怪物猎人世界：冰原》盾斧防御点（GP, Guard Point）窗口调节插件。
只做三件事：

1. **调 GP 窗口**：把每个 GP 动作的判定开始/结束帧往前、往后挪
2. **重命名动作**：面板里给每个 GP 动作起自己的名字
3. **重置命名**：一键恢复默认名字

不改无敌、不改状态位、不碰太刀。只挪 LMT 时间轴里 `mFlag1` 那个 GP 位的关键帧帧号。

---

## 安装

### 前置

| 要求 | 说明 |
|---|---|
| 游戏 | Steam 版 Monster Hunter: World（含 Iceborne） |
| SharpPluginLoader | 3.1.0（含 `winmm.dll`） |
| .NET 运行时 | .NET 11 Desktop Runtime（11.0.x） |

SharpPluginLoader 装法：把 SPL 的 `winmm.dll` 放到游戏根目录，`nativePC/plugins/CSharp/Loader/` 放它的核心文件。

### 放插件

把本包里的文件放到：

```
<游戏根目录>/nativePC/plugins/CSharp/
  GpTuner.dll
  GpTuner.json
  GpTuner.settings.json
```

> `GpTuner.settings.json` 可以不放——首次启动会自动生成一份默认配置（11 个盾斧窗口，全部偏移 0）。

### 启动

进游戏按 **F9** 打开面板（SPL 默认热键）。

---

## 用法

面板长这样：

```
GP Tuner (Charge Blade)
status: applied 11 window(s)
path: hm\wp\wp09\mot\w09_00\w09_00
list: loaded   windows: 11

[Apply] [Restore] [Reload] [Scan windows]
[x] Enabled
──────────────────────────────────────
Guard point windows   [Reset names]   (restore the original labels)

[x] [play] [GUARD_RELATED_107      ] [m107] vanilla 46-88 / 115f
      start [──●──] earlier    end [──●──] later
      now 46-88
...
```

### 调窗口

每个动作有两个滑块：

| 滑块 | 含义 |
|---|---|
| **start** | 正数 = 开始帧**提前**（窗口变宽），负数 = 延后（变窄） |
| **end** | 正数 = 结束帧**延后**（窗口变宽），负数 = 提前（变窄） |

拖动后**立刻生效**（自动 Apply）。下方 `now 46-88` 是当前实际窗口。

滑块范围按该动作的真实窗口长度动态计算，拖不出无意义的范围。

### 重命名

点 `[GUARD_RELATED_107]` 那个输入框直接改，改完自动存盘。

### 重置命名

点 `Reset names` → 所有动作名字恢复默认（如 `GUARD_TO_AXE_SLASH`）。

### 其它按钮

| 按钮 | 作用 |
|---|---|
| `Apply` | 重新把当前偏移写进游戏（一般不需要手动点） |
| `Restore` | 把所有窗口恢复成原版（并把滑块归零） |
| `Reload` | 重新加载盾斧的动作列表（换了武器/重新进任务后用） |
| `Scan windows` | 重新扫描动作表，**重建**窗口列表（会丢失所有改名和偏移，有二次确认） |
| `play` | 播放该动作，用来确认这一行是哪一招 |

---

## 已收录的盾斧 GP 动作（11 个）

| motion | 默认名 | 原版窗口 |
|---|---|---|
| 107 | GUARD_RELATED_107 | 46–88 / 115f |
| 123 | AXE_ATTACK_123 | 95–143 / 183f |
| 124 | AXE_ATTACK_124 | 70–109 / 136f |
| 125 | AXE_ATTACK_125 | 87–144 / 186f |
| 126 | AXE_ATTACK_126 | 87–144 / 186f |
| 130 | GUARD_COUNTER_130 | 11–50 / 65f |
| 161 | MORPH_161 | 0–15 / 45f |
| 162 | GUARD_TO_AXE_SLASH | 0–36 / 46f |
| 180 | ATTACK_180 | 38–77 / 109f |
| 250 | ATTACK_250 | 46–88 / 115f |
| 340 | ATTACK_340 | 10–26 / 193f |

`play` 按钮可以逐个听/看是哪一招。

---

## 配置

`GpTuner.settings.json`（和 dll 同目录）：

```json
{
  "Enabled": true,          // 总开关，false 时完全不写游戏内存
  "Tables": [ ... ],        // 原版基线，别手改
  "Windows": [
    {
      "MotionId": 162,
      "Name": "GUARD_TO_AXE_SLASH",
      "StartShift": 0,      // 正=开始提前
      "EndShift": 0,        // 正=结束延后
      "Enabled": true
    }
  ]
}
```

**注意**：游戏运行时如果开着面板改东西，插件会把内存里的配置写回文件——**想手改配置请在游戏关闭时改**。

---

## 原理（给想自己改的人）

盾斧的 GP 判定 = 动作时间轴里 `mFlag1` 的 bit28 为 1 的那段。

```
PlMotionCommon::mFlag1   member hash 0x6E63FBC7
GP 位                    bit28 (0x10000000)
窗口                    两个关键帧之间：一个置位、一个清位
```

插件只改**这两个关键帧的帧号**（`keyframe + 0x0C` 的 float），不动任何状态位。

LMT 通过 `ResourceManager.GetResource<MotionList>("hm\\wp\\wp09\\mot\\w09_00\\w09_00", ...)` 按路径加载，不需要装备武器、不需要进任务。

---

## 排错

| 现象 | 处理 |
|---|---|
| 面板没出现 | 确认 SPL 已加载（看 `nativePC/plugins/CSharp/Loader/SharpPluginLoader.log`），按 F9 |
| `motion list not loaded` | 点 `Reload` |
| 改了没效果 | 确认 `Enabled` 勾着；确认玩的确实是盾斧；点 `Apply` |
| 窗口数量不对 | 点 `Scan windows` 重建（会清空改名和偏移） |
| 游戏崩了 | 把 `GpTuner.dll` 从插件目录移走即可；本插件只改 LMT 内存里的 float，不会碰状态位 |

---

## 已知边界

- 只支持盾斧（charge blade），其它 13 把武器不适用
- 只支持 Steam PC 版 Monster Hunter: World / Iceborne
- 不支持冰原以外版本（MH Rise 等不适用）
- 文件格式基于 SPL 3.1.0 与游戏当前版本，换版本可能要重扫 `Scan windows`
