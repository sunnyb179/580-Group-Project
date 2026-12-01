# Double Daisy 三维母版

这是项目自行制作的 Blender 曲面几何，参考 `docs/moonlit-bloom/concepts-v2/03-botanical-props.png` 中的 Double daisy。没有嵌入第三方模型、贴图或生成式图片。当前阶段为 **DCC 棚拍及导出验证完成后交 Unity 验收的母版**，不代表整套场景已达到概念图效果。

- 实际高度 0.85 米，最低顶点为 0；Blender Z 向上，导出后 Unity Y 向上。
- 主花 14 枚外瓣、9 枚交错内瓣；左侧开放小花、右侧包合花苞；13 片长柄圆裂叶。
- 近景保留弯曲花瓣、主花外瓣薄壳、圆裂叶曲面和几何脊线；中远景是手工单独制作的几何简化。
- 一个 mesh、一个材质槽；`Color` 为线性 RGB；`PetalUV` 为局部曲面 UV；`BotanicalData=(kind, normalizedHeight)`，kind 0 叶茎、1 花瓣/花苞、2 花粉。
- 文件名 `DoubleDaisy_LOD0/1/2.fbx`，内部 mesh/object 名为 `DoubleDaisy_Near/Mid/Far`，避免 Unity 自动 LODGroup 命名误判。
- Blender 的正面为 -Y，相应 Unity 正面为 +Z。材质接入使用现有 Botanical shader，导入设置遵循同目录 README，不要以光照贴图 UV 覆盖 BotanicalData。

## 再现与检查

从项目根目录使用 Blender 5.2：

```powershell
blender --background --python ArtSource/BotanicalV3/author_daisy.py
```

默认只生成 `.blend`、`daisy-validation.json` 和三视图。追加 `-- --export` 会同时更新三个 FBX；`-- --export-only` 仅生成并导出模型，跳过棚拍。脚本保留现有 `.meta`。导出后运行：

```powershell
blender --background --python ArtSource/BotanicalV3/audit_daisy.py
```

该检查重新导入导出文件，验证单 mesh/材质、法线、两个 UV 通道、线性色彩、根部与实际高度，并记录零面积三角形。结果写入 `output/moonlit-bloom/v3/daisy-fbx-roundtrip-audit.json`。三档当前为 10,256 / 732 / 152 三角形；最终数值以该 JSON 为准。

三视图为真实 Cycles 棚拍：`output/moonlit-bloom/v3/daisy-front.png`、`daisy-side.png`、`daisy-threequarter.png`。它们使用中性的顶点色材质；Unity 自有纹理与灯光的最终效果需要在 BotanicalStudy 场景复核。
