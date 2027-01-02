# Device acceptance or live incidents

1. Read the [acceptance criteria](../measurement/perf-acceptance-criteria.md), the [five iron rules](../measurement/five-iron-rules.md), the [diagnosis tree](../measurement/diagnosis-tree.md), the rules below.
2. Follow [performance review](perf-review.md) if this expands into code optimization.

## On-device acceptance and live-ops remediation

Whenever on-device acceptance, a pre-launch pass, or live issue remediation is involved, recommendations must carry both of these measures. An editor-only view is not acceptable.

On-device baselines, measured with a tool on the device ([profiling tools](../measurement/profiling-tools.md)): state the acceptance metrics precisely — mean FPS, jank and BigJank (one common definition: a frame counts as a jank when it takes more than twice the mean of the previous three frames and more than 84 ms, two film frames at 24 FPS, and as a BigJank when it also exceeds 125 ms, three film frames; tools define jank differently, so write the tool's definition into the criteria), PSS peak, temperature and current draw — with baselines per target device tier, and mark which metric each fix is expected to improve. Live-ops remediation (Android vitals, Xcode Organizer, Firebase Crashlytics or Unity Diagnostics): interpreting crash rate, ANR, OOM, and stutter reports; symbolicating IL2CPP builds; top-N remediation. Live symptoms must flow back into the diagnostic tree for reproduction and localization.
