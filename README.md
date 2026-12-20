# KKS Studio Pro Suite

一套面向 **Koikatsu Sunshine (`CharaStudio.exe`, BepInEx 5 + Unity 2019.4)** 的独立模块化插件合集与纯离线专业中文词库。  
全系插件遵循 **「独立专精、零阉割手动参数、高清矢量字体、零快捷键冲突、预设持久化」** 的用户体验设计规范。

---

## 插件一览 / Included Plugins

| 插件目录 | 默认快捷键 | 核心定位与特色 |
|---|---|---|
| [`src/KKS-UnifiedBreastPhysics`](src/KKS-UnifiedBreastPhysics) | `Ctrl+Shift+B` | **统一胸部物理引擎 v3.0**：非阻塞 Postfix 兼容 Studio 原生左侧「柔软度 / 重量」滑条，提供惯性/重力/晃动精调与预设 |
| [`src/KKS-BetterPenetrationPro`](src/KKS-BetterPenetrationPro) | `Ctrl+Alt+P` | **真实交互物理引擎 v6.9**：PM 第一性原理精简首屏（佩戴者→受方真肤色色块→部位→一键开关+3D引导线+微调抽屉）、根骨 `shaftRoot` 纳入求解根治 202 顶点挤压、反向腰轴单调防回弯求解、按真实网格顶点的有符号末端深度计量、`DynamicBoneCollider` Z 轴缩放精确换算、次帧外部覆写诊断、零阉割保留原版 Studio 左侧 BP 全部 9 项手动参数（默认不隐藏原生左栏） |
| [`src/KKS-PenisWardrobePro`](src/KKS-PenisWardrobePro) | `Ctrl+Shift+P` | **外挂阳具衣橱 v1.5**：角色真肤色色块辨识、与 BP Pro 物理所有权协同防 DynamicBone 抢锁、修复全库自由搜索、一键「送入 BP Pro 弯曲插入」双向软联动、5 大分类分页 + 中英对照译名、替换/叠装模式 + 真卸载、三轴尺寸（写 KKPE）/位置旋转/防泥鳅 DynamicBone 4 参/材质预设与搭配预设 |
| [`src/KKS-StudioAhegaoPro`](src/KKS-StudioAhegaoPro) | `Ctrl+Alt+A` | **Studio 啊嘿颜表情工坊 v1.0**：纯 Studio 原生动态啊嘿颜（无需本体 `HFlag`），支持多人 1P/2P/3P 独立驱动、带中文名的眼/嘴/眉快捷选型、防狭长眼纯闭眼睁眼上限、实时眼球上翻/斗鸡眼/微颤、A/B 对比原表情 + 无损还原（绝不卡空白脸）、6 套学习预设 + 自定义预设保存 |
| [`src/KKS-StudioProEnhancer`](src/KKS-StudioProEnhancer) | `Ctrl+Alt+G` | **电影级光追 GI 与工作室优化 v2.4**：自动启用 SEGI 128³ 世界空间 GI + Full-Res GTAO + Temporal SSSR + ACES 电影色调、修复上游 SEGI Mip-5 `4/8=0` 报错、修复 `KKS_SceneBrowser` 与 `BrowserFolders` 重叠、Win11 + VNGE 退出防卡死、切场景自动/一键释放无效显存 |
| [`localization/zh-CN`](localization/zh-CN) | `Alt+R` 热重载 | **纯离线 Studio 动画与后期专业术语词库**（310 条 KKS 官方 00/01/70/71 + 常见 mod 动画通俗标准中文） |

---

## 本地编译 / Build from Source

仓库不包含任何游戏闭源程序集；编译时只需通过 `-p:KksGameDir` 指向本机 KKS 目录（`.NET SDK` 目标框架 `net472`）：

```bash
dotnet build src/KKS-PenisWardrobePro/KKS_PenisWardrobePro.csproj -c Release -p:KksGameDir="D:\Koikatsu Sunshine"
dotnet build src/KKS-BetterPenetrationPro/KKS_BetterPenetrationPro.csproj -c Release -p:KksGameDir="D:\Koikatsu Sunshine"
dotnet build src/KKS-StudioAhegaoPro/KKS_StudioAhegaoPro.csproj -c Release -p:KksGameDir="D:\Koikatsu Sunshine"
dotnet build src/KKS-StudioProEnhancer/KKS_StudioProEnhancer.csproj -c Release -p:KksGameDir="D:\Koikatsu Sunshine"
dotnet build src/KKS-UnifiedBreastPhysics/KKS_UnifiedBreastPhysics.csproj -c Release -p:KksGameDir="D:\Koikatsu Sunshine"
```

编译产物 `bin/Release/net472/*.dll` 复制至 `<KKS>/BepInEx/plugins/` 即可使用。

## 协作与 PR / Contributing

欢迎提交 Issue 或 Pull Request：
- 保持单插件职责清晰，不强制捆绑无关模块；
- 所有 IMGUI 面板请使用高分动态字体（如 `Microsoft YaHei UI`）并调用 `IMGUIUtils.EatInputInRect` 防止滚动穿透相机；
- 提交前请确保 `dotnet build -c Release` 0 警告 0 错误且不包含任何闭源游戏文件或个人路径凭据。
