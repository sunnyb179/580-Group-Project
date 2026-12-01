# ForestFinal 集成验收

> 后续风动复查修正了树木距离识别和数字裁剪，并补齐逐帧风、缓存和模式优化。当前风动/性能结果见 [风复查报告](../forest-wind-review/REPORT.md)。


2026-12-01。最终场景：`Assets/Scenes/ForestFinal.unity`。已保存，当前 Editor 停在该场景的 Edit Mode。

## 已完成的范围

| 项目 | 最终实现 |
| --- | --- |
| A：自然日光、轻薄林间体积光 | N 在原夜景和自然日光间平滑切换。白天渐出夜间调色、月光束和萤火虫发光；夜晚恢复原调色和自定义环境光 SH。日光体积按深度和实时树影积分。 |
| B：真正的体积云 | 保存的 3D 噪声密度、视线步进和向太阳的透射采样。Final 使用独立的较明亮云材质。云和日光体积在 Play 中水平跟随玩家，覆盖移动区域。 |
| D：统一画质菜单 | Esc 打开菜单并停止导览/Lab 自动移动。可调植被距离、亮度、FOV、Final 水面反射、移动画面效果和 FPS。保留 Final 的 Relative Datamosh，未启用旧 SpeedDatamosh。 |
| 风调试 | 画质菜单的 Wind debug 页；接入 Final 正在使用的风场，并按 Final 的地形显示。 |
| 场景内容 | 继续使用 Final 的地形、树、花草、建筑和程序生成方式。ForestDemo 的场景文件与拉取前备份逐字节一致。 |

原方案 C 的双树探针和成对八秒演示没有迁入 Final；原实验和全部旧资产保留在 ForestDemo。

## 使用方法

1. 在当前 Editor 的 ForestFinal 中手动按 Play。默认保留原来的夜景。
2. N 切换日光/夜晚。
3. Esc → Graphics：植被距离 32–128 m、亮度、视角、反射、画面效果、FPS。
4. Esc → Wind debug：调整风速、方向，选择 Gust field / Steady wind / Perlin noise；设置阵风半径、加速度和持续时间。
5. 选择粒子轨迹、流线、迹线、箭头、速度热力图；滚动页面可调显示高度、线宽、密度。Live preview 会在菜单打开时继续模拟，玩家相机保持停止。

风参数是当前 Play 会话内的调试值。图形选项单独保存到 Final 的偏好设置，不覆盖 ForestDemo 的偏好。

**高度的含义：** 当前风场是水平方向的 2D 场，显示高度调整调试线相对地面的高度，不改变真实气流随海拔的分布。热力图仍贴着地面。Final 植被接收玩家附近的一次风场采样，再由原 GPU 材质生成各自的摆动；调试图显示完整局部风场。

## 在 Inspector 中编辑

| 场景位置 | 参数 |
| --- | --- |
| Moon Light → LightEnvironmentController | 日光颜色、强度、角度、天空/地平线/地面补光、过渡时间 |
| Natural Daylight | 保存的白天调色 Volume |
| Volumetric Clouds | 体积边界、跟随相机、FinalDayClouds 材质的密度和覆盖率等 |
| Forest Sun Shafts | 体积边界；材质的密度、高度衰减、散射和采样数 |
| Forest Terrain and Creek → ForestWindField | 默认风速、方向、风模式、阵风位置/范围/强度/时长；该物体的旧地形生成组件仍关闭 |
| Wind Visualization | Final 地形与玩家引用，调试区域、显示高度等；默认关闭，由菜单启用 |
| Player → ForestGraphicsSettings / ForestFinalGraphics | 菜单默认值、Final 反射和渲染对象的接线 |

`Tools → Forest → Configure ForestFinal daylight and wind menu` 是显式的场景配置命令。它只在已打开的 ForestFinal 的 Edit Mode 中执行，保存对象和参数，不启动 Play，也不注册自动重启任务。

## 验证结果

- Unity 6000.3.25f1，继续使用已有 Editor。
- 运行时程序集和 Editor 程序集均编译通过。
- 最终 1920×1080 Play 验收：**25 项通过，0 项失败**，见 [逐项结果](checks.txt) 和 [结果摘要](playcheck-summary.json)。包括真实 N/Esc 输入、日夜恢复、菜单按钮回调、风模式、五种图示、GPU 风输入一致、画质接线和光效边界跟随。
- 现有 Editor 测试全部返回 Passed，包含 ForestWalk 重置、Datamosh 状态、Lab 操作和相关数学/历史控制测试。
- 七个相关 shader 的导入/运行后诊断均为空，见 [shader 记录](shaders.json)。
- 场景无丢失脚本，夜间调色引用已正确绑定到子物体。
- 已退出 Play、恢复输入焦点策略和此前的 Game View 尺寸；自动 tick、后台运行、旧测试队列和临时 update 回调均关闭/清空，见 [最终状态](final-state.json)。

复验脚本为 `AgentScripts/VerifyForestFinalIntegration.csx`，需在 Final 的 Play Mode 中通过脚本 runner 显式执行。它使用合成按键和 UI Toolkit 点击入口、临时调整运行时输入焦点策略，结束时恢复偏好/焦点并退出 Play，带 110 秒退出看门狗。此前也完成过一次实际鼠标事件点击的完整 24 项检查。该脚本不会自行进入 Play 或循环重启。

## 截图

### 日光

![日光](day.png)

### 林间视角

![林间日光](canopy-day.png)

### 风调试菜单

![风调试菜单](wind-menu.png)

### 原夜景恢复

![恢复后的夜景](night-return.png)

## 保留与限制

Git 已快进到 `44aa32d664bb3a39189ed55e36f54f8ed1f5e686`。拉取前的全部本地文件有独立备份，并保留安全 stash `dfdfd87bdedcebdca378ee30032a74d048f9f3d1`。四个重叠文件通过三方合并保留双方内容；Final 的集成继续建立在此基础上。

Final 保留原先的轻量水面反射策略；天空随日夜切换，但该反射相机仍排除空气效果层，新增的云体和日光体积也位于该层。没有另加一台 ForestDemo 反射相机。完整 95 秒/1.28 km 导览终点和 Windows 构建没有在本轮重跑；本轮检查了导览进入菜单后的停止与手动恢复，以及光效随移动视角的覆盖。

导入上游花朵模型时出现八条 LOD 文件命名警告；另有已存在的两条 Metal memoryless depth 提示。本轮未改动这些上游命名或渲染后端配置。截图中的 FPS 仅为当时 Editor 显示，不作为独立性能基准。
