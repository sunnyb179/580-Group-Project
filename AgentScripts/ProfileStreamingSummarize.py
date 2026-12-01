"""Reproducible summary of raw streaming capture; no Unity connection required."""
import csv
import json
import math
import pathlib
import sys

path = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else
                    "output/moonlit-bloom/streaming-baseline/baseline-long-frames.csv")
rows = [{k: float(v) for k, v in row.items()} for row in csv.DictReader(path.open())]
summary_path = pathlib.Path(str(path).replace("-frames.csv", ".json"))
report = json.loads(summary_path.read_text()) if summary_path.exists() else {}

def distribution(values):
    a = sorted(v for v in values if v >= 0)
    if not a:
        return {"samples": 0}
    return dict(samples=len(a), meanMs=sum(a)/len(a), medianMs=a[(len(a)-1)//2],
                p95Ms=a[math.floor((len(a)-1)*.95)], p99Ms=a[math.floor((len(a)-1)*.99)],
                maxMs=a[-1], over16_67=sum(v > 16.67 for v in a),
                over33_33=sum(v > 33.33 for v in a), over50=sum(v > 50 for v in a),
                over100=sum(v > 100 for v in a))

for key, column in (("frameTime","frameMs"),("mainThread","mainMs"),("streamer","streamMs"),
                    ("recenter","recenterMs"),("mountains","mountainsMs"),("ground","groundMs"),
                    ("water","waterMs"),("trees","treesMs"),("meadow","meadowMs"),
                    ("colliders","colliderMs"),("release","releaseMs"),("grass","grassMs")):
    if column not in rows[0]:
        continue
    report[key] = distribution(r[column] for r in rows
                               if column in ("frameMs","mainMs","streamMs") or r[column] > 0)
report["colliderWorkOver1Ms"] = distribution(r["colliderMs"] for r in rows if r["colliderMs"] > 1)
report["frameDurationLagFrames"] = 1
report["stageFrameLagValues"] = sorted(set(r["sampleFrame"]-r["stageFrame"] for r in rows))
report["longFramesMatchedToPreviousStreamingOver50Ms"] = sum(r["frameMs"] > 50 and i > 0 and rows[i-1]["streamMs"] > 50 for i,r in enumerate(rows))
report["worstStreamingFrames"] = sorted(rows,key=lambda r:r["streamMs"],reverse=True)[:12]
summary_path.write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
print(json.dumps({k:v for k,v in report.items() if k!="worstStreamingFrames"},indent=2))
