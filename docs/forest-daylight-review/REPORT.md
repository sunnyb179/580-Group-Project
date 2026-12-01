# ForestDemo：自然日光与轻薄林间体积光

2026-12-01。原工程、Unity 6000.3.25f1、URP 17.3、Metal / Apple M5 Pro。

## 查看效果

打开 `ForestDemo`，进入 Play 后按 **N** 切到白天。场景仍以原有夜景开始。日夜渐变约 3 秒。

![修改后的河岸](after.png)

[修改前同机位](before.png) · [关闭体积光](without-shafts.png) · [关闭体积遮挡](without-canopy-shadow.png) · [靠近树冠](canopy.png) · [移动后](canopy-moved.png) · [夜景](night.png) · [返回白天](day-return.png)

## 直接在场景里调整

| 场景对象 | 可调整内容 |
|---|---|
| LightEnvironment | Day preset 中的太阳颜色、强度、旋转、天空颜色、地平线颜色、地面反射补光颜色与白天阴影强度。 |
| Forest Sun Shafts | Transform 控制空气体积范围；选中后有线框。Mesh Renderer 的 `Thin canopy scattering` 材质控制密度、散射、朝向、有效距离、步数和遮挡。 |
| Natural Daylight | 已保存的全局 Volume，引用 NaturalDaylight Profile，包含 ACES 和轻度降饱和。白天权重 1，夜间权重 0，由既有昼夜控制器渐变。 |

所有新增对象在编辑模式通过当前 Editor 创建并保存；运行时计算光照与透射，不生成新的场景物件。当前环境补光为天空、地平线与地面的三色方向近似，不是实时多次反弹的全局光照。

## 最终参数

| 项目 | 值 |
|---|---|
| 白天太阳 | RGB 1 / 0.95 / 0.86，强度 1.25，旋转 34 / 145 / 0 度 |
| 天空补光 | RGB 0.44 / 0.53 / 0.65 |
| 地平线补光 | RGB 0.38 / 0.42 / 0.46 |
| 地面补光 | RGB 0.20 / 0.175 / 0.135 |
| 日间阴影强度 | 0.88，夜间恢复原值 0.6 |
| 阴影距离 | 64 m，保留原有四级阴影与 2048 阴影贴图 |
| 空气体积 | 中心 120 / 18 / 110 m，大小 320 / 38 / 320 m |
| 消光密度 | 0.0018 / m |
| 高度参考 / 衰减 | 4 m / 0.12 |
| 散射强度 / 前向性 | 1 / 0.45 |
| 最大积分距离 / 取样 | 45 m / 32 步 |
| 颜色处理 | ACES；饱和度 -10，额外对比度 0 |

光束沿视线累积单次散射与透射，在不透明表面的深度处停止。每个采样点读取实际世界位置的主光阴影贴图，树冠遮挡参与散射。像素采样偏移不随时间随机改变。云层和水面继续读取同一方向光。主相机和倒影相机已开启所需的深度纹理；日间颜色处理只在主画面最终合成时执行。

## 功能验收

| 检查 | 结果 |
|---|---|
| 体积光开关 | 同机位有可辨的光路与远近层次，树冠和河岸仍清晰；对照图已保存。 |
| 树冠遮挡 | 去掉散射积分中的阴影后，遮挡形成的光束结构改变；取样来自现有实时树影。 |
| 移动视角 | 保存靠近树冠及改变位置/朝向后的画面，并检查两段原有回放。 |
| 水面反射 | 开关倒影均留图，未见黑帧；倒影相机同样具备体积光需要的深度。 |
| 夜晚 | 检查到体积光 DayFade=0，日间 Volume 权重=0，环境回到 Flat。 |
| 再回白天 | DayFade=1、Volume 权重=1、天空为 light_daysky。 |
| 玩家与设置 | W 产生有效位移；Esc 打开时暂停，关闭后恢复。 |
| 编译 | 新增脚本和 Shader 无编译错误。 |

具体开关记录见 [checks.txt](checks.txt)，回放检查见 [replays.txt](replays.txt)。对照图取景参数见 [camera.txt](camera.txt)。

## 性能

1920×1080、64 m 树木距离、FOV 60 度、固定河岸机位、白天、倒影开启、速度滤镜关闭。VSync=0，目标帧率=-1。修改前预热后取样 4 秒；最终版本对体积光关/开、开/关各测一轮，每项预热 1 秒、取样 3 秒。

| 配置 | 平均 FPS | 平均帧时间 ms | P95 ms | 最大帧 ms |
|---|---:|---:|---:|---:|
| 修改前 | 102.70 | 9.737 | 11.802 | 12.749 |
| 自然日光，体积光关闭 | 96.03 | 10.414 | 12.673 | 13.167 |
| 自然日光，体积光开启 | 95.48 | 10.473 | 12.966 | 15.143 |

最终体积光开关的端到端平均差为 **0.059 ms**，在本机此机位下差异较小。完整改动相对修改前平均差约 0.736 ms，包含颜色处理、光照/阴影配置及散射。它们是 Editor 短样本，不等于 GPU 单项计时，也不代表不同方向、距离和设备都有相同成本。

原始数据：[修改前](before.csv) · [最终开关数据](shaft-cost.csv) · [汇总](summary.json)。

## 保存和退出

退出 Play 后恢复原有夜景状态，在同一个 Editor 中保存并重新打开 ForestDemo，核对新增物件、材质、Profile、昼夜引用、相机深度与后处理设置。最终自动 Play、自动重播和后台刷新状态见 [final-state.json](final-state.json)。测试用分辨率已恢复到原来的 Game 视图设置，个人图形偏好未改。

本轮没有迁移渲染管线或更换树木/地形素材。风场、CPU 树木变形、镜头回放与原有水面效果沿用现有实现。基线取图时已出现两条 Metal memoryless depth load/store 警告；它们在本轮光照代码加入前就存在。没有把清空 Console 当作修复。

## 改动文件

- `Assets/Scripts/light/LightEnvironmentController.cs`：方向环境补光、日间阴影强度、日间 Volume 渐变与夜间恢复。
- `Assets/Scripts/light/ForestSunShafts.cs`：场景体积的昼夜权重与编辑线框。
- `Assets/Scripts/light/ForestSunShafts.shader`：深度截断、实时阴影遮挡的散射积分。
- `Assets/Settings/ForestGraphics/ForestSunShafts.mat`、`NaturalDaylight.asset`：可编辑的已保存参数。
- `Assets/Settings/PC_RPAsset.asset`：阴影距离 50 → 64 m。
- `Assets/Scenes/ForestDemo.unity`：两件新增场景对象、日光配置、Profile 与相机引用。
