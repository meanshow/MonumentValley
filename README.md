# MonumentValley（Unity 纪念碑谷风格视错觉解谜游戏）

计算机图形学大实验：使用 Unity 复刻《纪念碑谷》风格视错觉解谜关卡。项目包含两个关卡场景，以及两关各自打包好的 Windows 64 位可执行版本。

## 直接运行

- 第一关：`Build/MV_Lvl01/MonumentValley.exe`
- 第二关：`Build/MV_Lvl02/MonumentValley.exe`

## 目录结构

| 路径 | 说明 |
| --- | --- |
| `My project/Assets/MonumentValley/Scripts` | 核心玩法脚本（角色寻路、视觉接缝、局部旋转、升降台、世界旋转、深度偏移等） |
| `My project/Assets/MonumentValley/Prefabs` | 建筑、场景装饰与机关预制体 |
| `My project/Assets/MonumentValley/ThirdParty` | Kenney、Quaternius 等免费低多边形素材 |
| `My project/Assets/Scenes/Lvl_01.unity` | 第一关场景 |
| `My project/Assets/Scenes/Lvl_02.unity` | 第二关场景 |
| `Build/MV_Lvl01`、`Build/MV_Lvl02` | 两关的 Windows 可执行版本 |
| `My project/Library` | 由 Unity 自动生成的缓存，未纳入版本管理 |

## 玩法与功能

- 固定正交相机，点击地面上的路径节点让小人在节点之间行走。
- 利用正交投影的视错觉：画面中贴合的断口会在旋转后自动接通或断开，角色的隐藏位置与脚下道路形成“走通”的路径。
- 第一关：靠近黄色把手可转动局部机关；升降台随踏上自动升降。
- 第二关：满足位置条件后转动整个关卡，先顺时针旋转 90°，再逆时针旋转 90° 返回。
- 鼠标滚轮缩放视角。

## 用 Unity 打开

- 编辑器版本：Unity 6000.0.85f2，渲染管线 URP。
- 打开 `My project` 目录，分别加载 `Assets/Scenes/Lvl_01.unity` 与 `Lvl_02.unity` 即可运行。