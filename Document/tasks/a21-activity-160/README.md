# 赫拉斯研究所 5×5 首版

[#160](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/160) 是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 65 项。主线基线 `9d90c7719`。[#157](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/157) 已交付现行 3×3 的核心入场、扣次、通关和掉落。旧版调查提交为 `a8141a745`。

## 规则与证据

| 项目 | 首版规则 |
| --- | --- |
| 入场 | 沿用格兰之森山麓 DGN3900、活动 2367、最低 50 级、单人、固定难度 1、怪物按入场角色等级。零疲劳可入，同角色 06:00 游戏日 3 次，与 3×3 使用同一计次，成功入场扣一次。 |
| 地图 | 在独立 PVF 中为 DGN3900 追加 maze index 1。原创 25 格按列往返连接，引用现有可用 MAP。保留 index 0 的原始声明。服务器以 `HerasTrial:Enabled` 选择 maze，默认为 3×3。 |
| 机关 | `(0,2)`、`(1,2)`、`(3,2)` 使用含 12577 装置的地图。装置上报后可看到抽取结果。击败守卫后走前方通道，服务端接受该通道或已公布的目标坐标，移动提交时消耗机关。 |
| 分支 | 每道机关有 25% 概率直接到中途首领 `(4,0)`，由 `HerasTrial:MidBossPercent` 调整。其余结果在本机关的候选点等权抽选：依次为 `(0,3)/(1,3)`、`(1,1)/(2,1)/(3,3)`、`(4,1)/(4,2)`。继续到 `(4,4)` 可遇隐藏首领。 |
| 增益 | 每次机关成功移图后，60 秒内击杀基础经验增加 40% / 30% / 20% / 50%，抽取权重 30 / 30 / 30 / 10。下一次传送替换并重新计时。离场丢弃本局增益。客户端通过现有系统提示看到数值，经验由服务端结算。 |
| 结算 | 中途房 MAP27120 搭载 64932 和守卫，隐藏房 MAP27112 搭载 64923。当前局真正清掉首领房后开启一次普通通关结算。零件 490002846 维持现有独立掉落和拾取，两个首领的必掉基数分别为 1 和 2，各另有独立 60% 机率掉 1。 |

- **历史资料。** 日服 2014-03-04 公告记录了 2 月 26 日实装及当期调整最终首领到达率。台服同期公告和国服玩家图文实录描述了 25 格、打碎移动机关、中途和隐藏首领。按玩法形态取材，首版拓扑、权重与增益系数由本服设计。 [日服公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=4921) · [同期台服公告转载](https://dnf.17173.com/content/2014-05-15/20140515185703829_all.shtml?_platform=PC) · [2014 玩家实录](https://games.sina.com.cn/o/z/dnf/2014-03-21/1559531481.shtml)
- **ContentStatic / ClientStatic。** 当前 dev 基线是 3×3，旧地图中仍保留装置、传送表和 60 秒属性增益声明。A21 两处构包发送空 CMD0408，成功处理读取坐标及结果标志。首版把该时长用于经验增益，物攻、魔攻与三速的原生下发、单位和 UI 仍待查。 [PVF 调查](../../outputs/heras-research-20261016/pvf.md) · [A21 发送点与应答](../../outputs/heras-research-20261016/a21.md)
- **UpstreamReference / 70Reference。** S4A21 有「取结果→后续移图消费→首领结算」链，Buff 只有日志，成功回复仅 1 字节。已调查的 70 样本无赫拉斯专用符号或字符串。 [参考核对](../../outputs/heras-research-20261016/70-upstream.md)

## 启用隔离演练

从独立服务端仓执行。输出文件应为新路径，源档是 ClientStore 的 `content:0.3.3-dev.1`。工具只在派生档中追加 maze 声明并引用原有素材。提交包含生成工具。

```powershell
New-Item -ItemType Directory -Force artifacts/a21-activity-160 | Out-Null
dotnet run --project Tool/PvfHerasTrialPatch -- 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf' artifacts/a21-activity-160/Script.pvf
$env:HERAS_TRIAL_PVF_PATH = (Resolve-Path artifacts/a21-activity-160/Script.pvf).Path
$env:PVF_ARCHIVE_PATH = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
dotnet test Server/tests/Dfo.Server.Application.Tests --filter 'FullyQualifiedName~Heras'
```

安排实机后，从 ClientStore 根目录运行以下命令。若 dev 补丁或本地启动器已升级，按其当前 `channels/dev.json` 选择配套版本。

```powershell
python -m clientstore derive content 0.3.3-dev.1 0.3.3-dev.heras160 --override "Script.pvf=<派生档绝对路径>" --mode copy --repo DNF-JP-86-Server --commit "<本地提交>" --build "dotnet run --project Tool/PvfHerasTrialPatch"
python -m clientstore channel set heras160 --content 0.3.3-dev.heras160 --patch 20261114.1 --launcher-local 1.0.0+e518d7f
python -m clientstore client new --channel heras160 --profile trace --server "http://127.0.0.1:<隔离网关端口>/"
```

隔离 Host 使用同一派生档作为 `PVF_ARCHIVE_PATH`，设置 `HerasTrial__Enabled=true`、活动 2367 开启、`Database__Path` 指向独立测试库，使用空闲的 HTTP、Channel 与 Game 监听及同一组通告端口。用独立库的 50 级以上角色和符合 Launcher 配置的 Gate token 登录。配置项关系可照仓库 [Host 独立启动夹具](../../../Server/tests/Dfo.Server.Host.Tests/EndToEndHostHarness.cs)。测试完恢复 3×3 时，把独立 Host 的 `HerasTrial__Enabled` 设回 `false` 并重启，客户端可回到既有 dev 内容。

## 自动验证

- 生产注册的 A21 解码、命令分发、事务与编码已走通。独立 SQLite 夹具覆盖中途和隐藏首领、扣次、真实房间演员死亡、机关格式拒绝、未清守卫和未触发机关时的移图拒绝、合法重复及旧帧回放、不同落点、经验增益到期、零件拾取与重复拾取、重复通关提交、机关待消费时放弃。
- 真实 dev PVF 覆盖默认 3×3、入场券及零件回归。独立 Host 使用派生档完成启动和 TCP 登录握手。候选副本流程由注册协议夹具验证。
- 构建为零警告、零错误。应用回归 319 项、内容回归 35 项及隔离 Host 握手 1 项通过。协议套件中两个选角快照测试在干净基线 `9d90c7719` 重现相同签名差异和 73/74 帧数差异，单独排除这两项后其余 2,864 项通过。原始 TRX 留在工作树忽略目录 `artifacts/a21-activity-160/`。

## A21 实机步骤

1. 将隔离服 `HerasTrial__MidBossPercent` 设为 `100`。进入山麓选择赫拉斯研究所，检查 5×5 小地图、剩余次数减少 1、疲劳不变。逐房清怪，前两次移图均向下。
2. 在首个机关房打碎装置，确认有结果提示。清掉守卫后走下方门，检查抵达中途首领房和 60 秒经验提示。对比增益有效期内外同类型、同等级怪物的击杀经验。
3. 清掉首领房，检查通关界面、地上零件和拾取后的背包数量，回城重登核对零件与剩余次数。再次尝试时检查已有次数按同一账本结算。
4. 将隔离服 `HerasTrial__MidBossPercent` 设为 `0` 后重启，用有余次的角色复测深层路线。列内方向交替为下、上、下、上、下。首个机关落到第二列时，先下到第二列最底，再左转回第一列最底，清完房间后从右门回第二列。首个机关落到第一列时，继续向下到底，再向右进第二列。确认两种走法都能从第二列最底向上推进。后续随机转移以新房间为准，沿第 5 列向下抵达隐藏首领并核对结算、掉落。
5. 在另一次入场中，破机关后于移图前放弃或断线。重登检查次数已扣、角色回城、旧目的地和经验增益已清除。用原 dev 客户端和关闭开关的独立 Host 回归 3×3。

原生客户端仍需核对装置是否发送 CMD0408、结果文字与标志的对应、非相邻 `START_MAP` 的落点和中途首领的结算演出。trace 保留 `001C/0408/002D/001D/001F`；如果装置未上报或出口未开，记录当前 MAP、装置是否可打、清怪状态和相邻门的表现。候选沿用正常门请求推进，`0226` 条件门条目、`0138` 和 `022F` 的原生衔接留待实机取证。

### 实机发现的折返卡门

首次深层实机到达 `(1,3)` 后，从 `(1,4)` 向左回到 `(0,4)`。房间 27104 清怪完成，上门可用，客户端没有发出向 `(1,4)` 的 `002D`。该房右门声明为 `(1848,255)`，同门型房 27108 的右门为 `(848,155)`。派生 5×5 改用 27108，并把另两处折返点换成同门型房 27124、27111，避开原房 27118 的上门 Y `-245` 和 27105 的下门 Y `922`。修正档通过 29 项赫拉斯自动回归，现有的 3×3 声明继续来自原档。

2026-12-04 的 A21 实机复测中，角色 1123 从第一列底部 `(0,4)` 向右进入 `(1,4)` 并继续向上，后续也走通 `(2,4) → (3,4) → (3,3)`。三处机关实际落点依次为 `(0,3)`、`(2,1)`、`(4,2)`。隐藏首领在 `(4,4)` 的 MAP27112 被击败，耗时约 2 分 17 秒，服务端记录一次结算和 4 个地面掉落。当前测试库的当日入场计数为 3。上方 `(3,0)` 折返点和本局的零件拾取、60 秒经验增益显示没有实机验证。隔离日志 `host-20261204-232650.stdout.log` 的 1353、1989、2477、2481 行记录了换列和结算。

同日释天在第二道机关抽中 `(1,1)` 后清掉 MAP27106 的全部守卫。下门可返回 `(1,2)`，原上门坐标 `(1393,646)` 没有产生到 `(1,0)` 的移图请求。该格改用同门型 MAP27101，实机先前已从该房型的上门 `(107,100)` 走回第一列顶端。换档后需让释天复走 `(1,1) → (1,0) → (2,0)`，验证第二列上门和第三列入口。隔离日志 `host-20261204-232650.stdout.log` 的 5613、5745、6255 行记录了该次落点、清怪和折返。
