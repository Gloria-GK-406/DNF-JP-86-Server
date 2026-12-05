# 勇士与魔豆 · 本地首版

[#534](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/534) 是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 63 项。实现基于远端主线 `9d90c7719` 的独立工作树 `task/a21-activity-534`。真 A21 客户端验收待安排。

## 候选玩法

| 环节 | 本地首版规则 |
|---|---|
| 开放 | GM 托管活动 2334 默认关闭。设定起止时间再开启，期次由 GM 管理。 |
| 采集 | 推荐等级范围内的普通副本完成有效结算后，每个结算角色收到 4 片魔豆藤叶 `490001020`。按角色和当局去重。活动没有额外的每日收叶或合药额度，普通副本仍按其疲劳规则执行。练习模式、专属活动副本和不适正的普通图不给叶。 |
| 合成和培育 | PVF 配方每 4 片叶合成 1 瓶咻咻药剂 `490001021`。药剂按 PVF 的 `[waste]` 显示在消耗品栏。普通城镇或赛丽亚房间可右键背包药剂，在赛丽亚房间也可点豆藤菜单「栽培豆藤」。两个入口共用培养结算，每次成功扣 1 瓶并升 1 阶段。每角色每期存初始／成长一／成长二／成熟四阶段，重登从 SQLite 恢复。成熟时再次培育保留药剂。 |
| 入场 | 成熟后从魔豆藤进入 DGN4122。仅限单人、非地狱、非练习，不扣疲劳。接受 PVF 活动难度 0 和常规难度编号 3。成功建局时消费成熟状态并归零，准入失败保留进度。主动放弃已入场的挑战仍视为用掉这株魔豆。 |
| 挑战 | 读取 PVF 的单房间和巨人脚。按入场随机种子约 10% 选 `25602 / 110253` 克洛诺斯，其余选 `25601 / 110252` 普通巨人之足。脚的等级随角色。 |
| 结算和兑换 | 实际击破本局巨人脚时发巨型黄金蛋 `490001023`，普通 1、克洛诺斯 2，重报同一死亡只结算一次。回赛丽亚房间后通过 NPC 20145、商店 1272，以 PVF 定义的价格和限购交换，例如 2 蛋换 1% 成长胶囊 `490001016`。已开局的挑战即使活动中途关闭仍能结算。 |

叶和金蛋使用现有系统邮件投递。首版的推荐通关发叶方式、角色级养成、入场时归零和克洛诺斯概率是本服选择。奖励数量可用宿主配置 `Beanstalk:LeavesPerClear`、`Beanstalk:NormalEggs`、`Beanstalk:KronosEggs` 调整，接受 1–100。阶段写入与耗药、成功入场同事务。数据库从 v64 升 v65，迁移新增空表 `event_beanstalk`。

## 依据与适用范围

- **2016 年国服同期资料**记录推荐地下城采集、四叶合药、四阶段、击破大脚和金蛋兑换。同期攻略提及稀有脚和回城还原，体验服报道对可入场阶段的描述不同。本版采用 3 月 24 日版本攻略的成熟后入场。日服原服开放期与完整规则待取样。可找到同期玩法截图和视频索引，视频源及国服原公告未取得可独立核验的正文。[17173 3 月 24 日版本记录](https://dnf.17173.com/content/03222016/142006448_all.shtml) · [同期掉落及兑换攻略](https://www.jb51.net/gonglue/443900.html) · [体验服实录索引](https://www.962.net/wz/147369.html)
- **ContentStatic / Confirmed**。Dev PVF 的 `npc/chn_event_2016_fighter_and_beantree.npc` 绑定活动 2334、NPC 20145、商店 1272。叶的 `[compound item]` 指向药，药的 `[compound need material info]` 反向声明 4 叶。DGN4122 声明一人、不耗疲劳、禁练习，以及两张阶段相同的脚房资源。Dev 和 upstream 共用的四张赛丽亚房间图中均无该 NPC 放置。本地工具只为这些文件补放置记录，引用已有 NPC 和活动资源。
- **ClientStatic**。镜像 `dnf-dump-20260922-194214-883-23144 / DNF-memory-rva.bin`，SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`。查到活动日历参数、培育请求、成长投影和进入副本的菜单路径。证据与抓包边界见 [0x04C5](../../../protocol/game/client-to-server/0x04C5.md)、[0x04C6](../../../protocol/game/client-to-server/0x04C6.md)、[0x049D](../../../protocol/game/server-to-client/NOTI-0x049D.md) 和 [0x006C](../../../protocol/game/server-to-client/NOTI-0x006C.md)。
- **70Reference / 上游参照**。旧单体和台服 70 已解包索引未找到此活动专属实现。ServerS4A21 `5ea893b` 有两条培育枚举和普通合成路径，未找到本活动培育／入场／发奖 handler。通用合成按槽或模板 ID 解释的方式可参照，其设计图读取器不处理魔豆叶的互引配方。 [ServerS4A21 协议枚举](https://gitgud.io/rewio/ServerS4A21/-/blob/1870c85860375f7232a022b6b1b98e78cf840e4f/Server/DfoServer/Network/Core/PacketTypesA21.cs#L2452)

## 本地准备与实机验收

1. 从服务端仓库根目录使用下方命令生成测试 PVF。输入使用 Dev `content:0.3.3-dev.1`，源哈希 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。支持右键用药的输出哈希为 `1847C48ACEA33ECCC24D268108DA6F1C68D8C93013E443449CA5932013C0A00E`。工具在共用赛丽亚房间图补 NPC，并为咻咻药剂配置 A21 右键动作。已有输出时可校验后复用，或指定另一个新输出名。

   ~~~powershell
   New-Item -ItemType Directory -Force artifacts/a21-activity-534 | Out-Null
   dotnet run --project Tool/PvfBeanstalkPatch -- 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf' artifacts/a21-activity-534/Script-right-click.pvf
   Get-FileHash -Algorithm SHA256 artifacts/a21-activity-534/Script-right-click.pvf
   ~~~

2. 测试时在 ClientStore 用 `derive content 0.3.3-dev.1 <独立测试版本> --override "Script.pvf=<产物绝对路径>" --mode copy --repo DNF-JP-86-Server --commit <本地提交> --build "Tool/PvfBeanstalkPatch"` 登记。用 `channel set beanstalk-534 --content <独立测试版本> --patch 20261114.1 --launcher-local 1.0.0+e518d7f` 创建独立通道，再用 `client new Client-534-Beanstalk --channel beanstalk-534 --profile trace --server <隔离服 URL>` 创建客户端。隔离 Host 使用同一份候选 PVF、独立 SQLite 和监听端口。全新库可直接初始化，旧测试副本用 `dotnet run --project Tool/DbMigrate -- <测试副本>` 升到 v65。
3. 先在 GM 停用活动，选角进赛丽亚房间确认豆藤不显示。配置有效期、开启，再选角。确认 NPC 出现，能打开兑换商店，初始不提供可用的入场选项。抓取 `NOTI 0x006C` 和 `0x049D`。
4. 选推荐等级相符的普通图，完成战果结算。领取邮件，连续三次合计 12 叶。在背包逐次右键藤叶，每次 4 叶合成 1 瓶药。合成无需接任务。2026-12-05 实机右键抵达 `CMD 0x0204` 动作 `0x83`；通用 `CMD 0x0019` 的两个来源模式也继续使用同一配方。核对叶与药的数量刷新，并用普通低级图和练习模式各跑一次作对照。
5. 在城镇从背包右键第一瓶，核对扣 1 瓶和升一阶段。回赛丽亚房间从豆藤菜单点「栽培豆藤」，核对扣第二瓶。重登后确认阶段和余量，继续培育至成熟。若有多余药剂，再右键或点菜单，余量应保持原值。2026-12-05 已实机分别确认菜单 `CMD 0x04C5` 和 [背包右键 `CMD 0x0204`](../../../protocol/game/client-to-server/0x0204.md#魔豆藤叶合成动作-0x83) 的扣药。右键实机从初始升到成熟后继续点击，第四瓶仍在背包。
6. 成熟后单人点入场，确认 `CMD 0x000F / 0x0010`、进入 DGN4122 与实际巨人脚。打倒巨人脚后完成战果、回城，领取金蛋，核对普通／克洛诺斯数量与豆藤重置。若想一局验证兑换，可将两种金蛋配置临时设为 2。用 2 蛋在豆藤商店兑换 1% 胶囊。重复尝试空余额兑换，验证不给第二份奖励。
7. 下轮分别验证提前入场、组队入场、成功入场后放弃，以及期次到期或关闭。对照 NPC 隐藏、材料未误扣和已取得资产；保留客户端、PVF 哈希、收发帧与测试库记录。

2026-12-05 实机在 DGN4122 的克洛诺斯房间 `25602` 已完成加载、击杀和战果结算，随后请求 `0x0046` 等待牌面，旧构建未回复。修正后，1123 在普通巨人房间 `25601` 完成击杀、战果结算和空牌面应答，随后通过 `0x0048` 正常回到赛丽亚房间，用户确认本次流程正常。自动回归覆盖空牌面、60 秒回城期限、手动回城和金蛋兑换。

## 自动演练

~~~powershell
$env:PVF_ARCHIVE_PATH = (Resolve-Path artifacts/a21-activity-534/Script.pvf).Path
dotnet test Server/tests/Dfo.Server.Host.Tests --filter 'FullyQualifiedName~BeanstalkTests'
~~~

隔离宿主通过动态 HTTP 端口、临时 SQLite 和现有协议命令链演练。测试用标准推荐副本的结算夹具触发采叶，活动副本本身走选图、入场、加载和真实 PVF 怪物死亡的服务端路径，随后走邮箱领取和购买。原始日服包、客户端动画与菜单渲染由上面的实机步骤补验。

另核对了 v64→v65 的迁移、既有托管活动录制、普通设计图和 GM 前端测试。Protocol 全量运行有两项选角基线失败。在相同 PVF 下由干净的 `9d90c7719` 复现相同差异，分别是帧数 73／74 和既有录制第 13 帧的哈希。
