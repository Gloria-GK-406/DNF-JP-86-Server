# 史诗碎片加百利取证与验收契约（#36）

## 范围与交付

核对 [Issue #36 的最新校准](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/36#issuecomment-7240506919) 和远端 `main` 基线 `d51f0f5b367f137ff3db275be73098bd74918fa8`。本任务覆盖深渊碎片商人、选定目标、金币换料和碎片成交。金币秘密商店由 PR #399 合入（`bfbece062`），图鉴制作由 `e3378e2d2` 接入，正常路径实机见 [0x0313](../../../protocol/game/client-to-server/0x0313.md)。称号簿与其他收藏留在各自任务。

正式实现以 `e147abefe` 为基线，复用副本运行状态、选中会话、账号图鉴和角色金币事务。采样服的固定目标、候选和出场条件仅用于取证。正式实现按下面的 JP86 配置执行，原版的概率和候选算法仍待取证。

## JP86 服务端配置

- 深渊怪物组和所在房间均清场后，每次副本只掷一次。符合条件的队员各自得到交易资格。默认 `EpicPieceShop:AppearanceChancePercent=3`，以百分数配置，允许 0 到 100 和最多两位小数。0 禁用，100 用于隔离验收。
- 目标取自当前图鉴及装备资料。材料按武器、防具、首饰、特殊装备四类划分，抽三种目标同类和两种其他类，排除目标与重复。每个池先用同穿戴等级，凑不齐才放宽到最近能凑齐的等级差。例如 65 级图鉴只有魔法石，黄金石的两种异类材料从 70 级抽取。
- 选定后本次副本锁定目标。换料每次十万金币，最多五次。成交消耗五种碎片各十片，增加目标五片，每名参与者每次遭遇限成交一次。定价、次数和数量来自 dev PVF。
- 副本运行保存每位参与者的目标、材料、次数与成交状态。正式服回房重投影商人，重选原目标恢复报价及换料次数。回房界面效果待 A21 复测。多人商窗锁门的触发与解除仍待原版证据。

## 证据与实现约束

- [NOTI 0x02E8](../../../protocol/game/server-to-client/NOTI-0x02E8.md) 记录日服 Act17 公告、NPC 1130、动态出现及客户端重置行为。[NOTI 0x02E9](../../../protocol/game/server-to-client/NOTI-0x02E9.md) 记录五格列表、PVF 配比与不同版本的候选规则。日服公告的四张原图已复核，依次显示目标与五格需求、十万金币换料确认、换得五片确认、完成弹窗。
- [CMD 0x032E](../../../protocol/game/client-to-server/0x032E.md)、[0x032F](../../../protocol/game/client-to-server/0x032F.md)、[0x0330](../../../protocol/game/client-to-server/0x0330.md) 记录三步请求及 ACK 行为。反汇编取自两份 ClientEvidence 登记的 b1 镜像，样本搜索限于本仓 `protocol/patterns/data/traces` 和 `ClientEvidence/traces` 的可检索帧日志。这两处分别扫描 10、39 个 `.jsonl/.log/.json/.txt` 文件，未找到可用于本链的带号帧。旧捕获对空体及接收 selector 有盲区，见[证据规范](../../../protocol/evidence.md)。原生日服完整线序仍待取证。
- **70Reference**。用仓内 `70-inspect.py` 搜索已登记的 70 `df_game_r` 的符号和字符串，`EpicPiece`、`PieceExchange`、`EpicPieceShop`、`Gabriel`、`Gbriel` 及分隔拼法均无匹配。70 的深渊流程可以对照，当前未获得同期碎片商人规则。[70 ELF 身份和探针](../../abyss-research-20261007/70-reference.md)
- **CurrentImplementation**。地下城运行状态持有遭遇与参与资格，参与者的已锁目标、列表和换料次数随同一副本运行管理。金币复用 `PlayingCharacter.TrySpendGoldAsync`，碎片复用 `EpicBookDomainService` 的账号余额。换料需要在扣费成功后提交新列表与次数，成交须对五笔扣除、目标增加和一次成交资格做原子处理；提交后再投影 [NOTI 0x0465](../../../protocol/game/server-to-client/NOTI-0x0465.md) 与相关 ACK。目标余额上限须在扣料之前校验，重复、并发、断线和事务失败均不能再次扣费或部分扣料。

## 独立自动验证

- 对两个 A21 b1 PE 比对 18 段指令，核对 `0x02E8` 的重置与生成、`0x02E9` 的字段读取、三步请求构包及回执的状态变更。使用仓内 `PvfProbe` 直接读取 dev 与 upstream 两份归档中的 `Etc/EpicPieceShop.etc`、`npc/npc.lst` 的 `1130` 条目及对应 NPC 定义，两份结果一致。档案哈希见 [0x02E8](../../../protocol/game/server-to-client/NOTI-0x02E8.md)。
- `dotnet test Server/86JP.Server.slnx -m:3 --filter 'FullyQualifiedName~EpicCraft|FullyQualifiedName~EpicBook|FullyQualifiedName~SecretShop'` 使用只读 dev PVF 与工作树内的临时目录，40 项通过、0 失败、0 跳过。覆盖既有图鉴事务和金币秘密商店，这是取证阶段对既有路径的回归。正式实现的验证见下文。

- 正式实现用只读 dev PVF 运行 `dotnet test Server/86JP.Server.slnx --no-restore -m:3 --filter 'Category=Unit|FullyQualifiedName~EpicPieceShopTests'`，共 2331 项通过、0 失败、0 跳过。新增 7 项覆盖深渊房和开关、A21 编码、实际注册的兑换命令、付费与缺料拒绝、重复请求、SQLite 回滚，以及黄金石和修罗之戮的真实 PVF 报价。
- 整体构建通过，无警告或错误。追加筛选的状态清点、写入口清单与普通秘密商店各有一项失败，在同一主线基线 `e147abefe` 上独立复现。原始输出保存在工作树的忽略目录 `artifacts/issue-36/formal/`。
- 隔离 TCP 冒烟通过登录、建角、选角和首次接取两项任务，dev PVF 成功预热 710 个碎片候选。旧探针对重复接取任务 1016 要求幂等成功。当前构建与未改动的 `e147abefe` 均返回 `00 12`（任务已激活），因此探针整体退出 1。它未驱动碎片商人的 A21 界面。
- 变基至主线 `41c853cbb`（#548）后，交易回包及出场、回房通知绑定到精确选中会话。Release 构建无警告、无错误，使用只读 dev PVF 重跑 Unit、碎片商人、击杀投影、离场、深渊入场与结算测试，共 3046 项通过、0 失败、0 跳过。生产项目引用检查通过。正式版的 A21 实机步骤如下。

## 待实机取证与验收

固定出场、目标和候选的隔离采样已覆盖单人商人交互、付费换料与黄金石成交，也记录了修罗之戮的目标请求。[实机记录](Playtest.md)

正式版本的隔离实机验收可用角色 `1123`，以 `EpicPieceShop__AppearanceChancePercent=100` 进「谜之觉悟」主动深渊。清空深渊房后选择修罗之戮，核对五格报价。记录报价材料和金币，换料一次核对扣费及新报价。备齐新报价材料后成交，核对五种材料各减十片、目标加五片。再次兑换应被拒绝，正常退出重登仍应保持成交后的余额。另起一局验证进房、关窗重开、回房与次数恢复。

1. 在具备碎片商人行为的 A21 参照环境，角色先解锁同一张普通深渊地图，分别走无深渊、主动邀请函、组队随机深渊。随机房正样本可参照 [#140 的暗黑圣战 73](../a21-issue-140/evidence-and-acceptance.md)，该记录只验证了本服随机深渊投影。用带 selector 的双向日志同时记录深渊怪物组结束、房间清场、全图结算、`NOTI 0x02E8`、NPC 出现及可点时点。自然样本缺少出现帧时记作未观察到。概率分母仍须可信的服务端规则或原始配置证据。
2. 对出现过的场次记录 NPC 菜单，选图鉴目标并确认。比对装备 ID 和碎片 ID、`0x032E`、ACK 和 `0x02E9`。用不同装备类型和等级的目标核对五格候选，记录下架装备、已持有数量及付费换料是否改变候选来源。验证关窗重开、离房回房时目标、列表与次数的恢复。
3. 在可控样本分别验证正常换料、金币不足、次数耗尽、少一种材料和正常成交。记录双方帧序、金币与五种材料的绝对余额、目标增加、完成窗、重复确认与重登余额，核对失败确实无资产变化。用双人样本核对出场范围、各自选项和通道门锁定及解除时点。
