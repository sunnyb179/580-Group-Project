# 月隐花境 · 第二轮设定与实现验收

三张概念图由内置 image_gen 生成，作为设计目标，不代表 Unity 实机截图。图片在 `concepts-v2/`。本轮直接采用统一的深青森林、银蓝月光、紫/蓝/奶白花瓣和局部橙色火光。

## 空间与探索

河岸起点 → 小屋前营火清地 → 石桥 → 对岸河道 → 密林蜿蜒小路 → 森林环抱的花海 → 北侧出口。桥沿用 z=72；营火中心(97,69)，半径4.5m清地；花海中心(185,181)，半径约25×29m；木桩在中心左侧(176,180)。林带包围花海，入口转弯遮挡视线。路径避免布满装饰物，植物边缘不规则渐变。

## 素材家族

| 家族 | 形态、比例 | 材质和运动 | 实时预算/策略 |
|---|---|---|---|
| 月百合 | 约1.5m、6片宽大反卷瓣 | 奶白、温暖花蕊、柔软月光边缘 | 三档同源几何LOD，GPU实例与风 |
| 绒杯花 | 约1.1m、宽圆五瓣、饱满杯形 | 薰衣草紫、中心渐变 | 内外区域同一个花型库 |
| 重瓣雏菊 | 约0.85m、双层长圆瓣 | 长春花蓝、浅花心 | 不铺成整片单色条带 |
| 铃花穗 | 约1.8m、弯茎垂铃 | 紫色、少量较深瓣尖 | 少量高株穿插 |
| 林下植物 | 细草、宽叶、羽状蕨，0.1–1.8m，少量2.5m | 青绿/鼠尾草绿，姿态差异 | 密度聚簇、距离裁剪 |
| 木桩与斧 | 桩宽约2.2m、高1.2m | 裂纹年轮、苔藓根、木柄金属刃 | 合并几何、简单碰撞 |
| 营火 | 不规则鹅卵石圈、焦木、3根棉花糖签 | 小范围暖光、细烟与少量火星 | 一个无阴影局部灯，限制透明覆盖 |

## 光与空气

森林用暗部围合，花冠比背景亮；不要把全部花做自发光。斜月光与天空月亮方向一致。少量风线从低到高/从高到低弯曲掠过；近处青烟小而薄，远雾负责层次。花瓣、萤火虫与风共享方向但不同频率。河边蛙叫轻声间歇出现。

## 性能验收

旧版本核心区域的约114fps不能代表长距离区块加载。新测试必须沿河持续跨越多个80m区块，记录帧时间P95/P99/最大值，以及生成、远山、碰撞阶段耗时。区块按毫秒预算拆分，提前准备碰撞，避免在移动帧同步做完整生成。图像与实际运行帧数都确认后再报告。

## 研究记录

第一轮：作者环境拆解，确定形体、林地围合和颜色层次。
- [Johan Handin — Forest of Slumber](https://johanhandin.com/stylized-environment)：植物与世界空间色差、风、苔藓变化。
- [Julia Cui — Magic Moorland](https://experiencepoints.squarespace.com/julia-cui-magic-moorland)：作者讲解路径引导、前中远景、雾与统一形体。
- [Parallel Studio — Huygens Flowers](https://parallelstudio.tv/work/huygens-flowers)：动画植物森林的层次与形状语言。

第二轮：花草制作、探索路线和实时实现研究。
- [Anna Markova — Stylized Meadow with Flowers](https://anna_markova.artstation.com/projects/NyoqRJ)
- [Viktoriia Zavhorodnia — Stylized Flowers](https://akbutea.artstation.com/projects/VynVDR)
- [GDC — 3D Concept Art for Environment Production](https://www.gdcvault.com/play/1026765/Art-Direction-Summit-Better-Stronger)

参考作品仅用于研究，不把图片或模型作为未经许可的游戏资产。具体音频和外部贴图来源继续记录在 Assets/MoonlitBloom/Art/SOURCES.md。
