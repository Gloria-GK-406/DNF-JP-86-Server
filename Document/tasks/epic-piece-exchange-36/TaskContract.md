# 史诗碎片加百利取证与验收契约（#36）

## 范围与交付

核对 [Issue #36 的最新校准](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/36#issuecomment-7240506919) 和远端 `main` 基线 `d51f0f5b367f137ff3db275be73098bd74918fa8`。本任务覆盖深渊碎片商人、选定目标、金币换料和碎片成交。金币秘密商店由 PR #399 合入（`bfbece062`），图鉴制作由 `e3378e2d2` 接入，正常路径实机见 [0x0313](../../../protocol/game/client-to-server/0x0313.md)。称号簿与其他收藏留在各自任务。

生产接入依赖可核实的出场策略、候选规则及回房和离店行为。现有证据可确认玩家流程、静态报文结构和定价。深渊模式细分、概率量纲、精确候选池与回房线路仍缺证据。本轮提交取证结果，服务端还没有碎片商人入口和兑换处理。本轮实机安排由用户另定。

## 证据与实现约束

- [NOTI 0x02E8](../../../protocol/game/server-to-client/NOTI-0x02E8.md) 记录日服 Act17 公告、NPC 1130、动态出现及客户端重置行为。[NOTI 0x02E9](../../../protocol/game/server-to-client/NOTI-0x02E9.md) 记录五格列表、PVF 配比与不同版本的候选规则。日服公告的四张原图已复核，依次显示目标与五格需求、十万金币换料确认、换得五片确认、完成弹窗。
- [CMD 0x032E](../../../protocol/game/client-to-server/0x032E.md)、[0x032F](../../../protocol/game/client-to-server/0x032F.md)、[0x0330](../../../protocol/game/client-to-server/0x0330.md) 记录三步请求及 ACK 行为。反汇编取自两份 ClientEvidence 登记的 b1 镜像，样本搜索限于本仓 `protocol/patterns/data/traces` 和 `ClientEvidence/traces` 的可检索帧日志。这两处分别扫描 10、39 个 `.jsonl/.log/.json/.txt` 文件，未找到可用于本链的带号帧。旧捕获对空体及接收 selector 有盲区，见[证据规范](../../../protocol/evidence.md)。原生日服完整线序仍待取证。
- **70Reference**。用仓内 `70-inspect.py` 搜索已登记的 70 `df_game_r` 的符号和字符串，`EpicPiece`、`PieceExchange`、`EpicPieceShop`、`Gabriel`、`Gbriel` 及分隔拼法均无匹配。70 的深渊流程可以对照，当前未获得同期碎片商人规则。[70 ELF 身份和探针](../../abyss-research-20261007/70-reference.md)
- **CurrentImplementation**。`DungeonRunStore.Model` 已在深渊怪物组结束时收束掉落，可作为核对出现判定的现有时点。将来由地下城运行状态持有遭遇与参与资格，参与者的已锁目标、列表和换料次数应随已证实的遭遇生命周期管理。金币复用 `PlayingCharacter.TrySpendGoldAsync`，碎片复用 `EpicBookDomainService` 的账号余额。换料需要在扣费成功后提交新列表与次数，成交须对五笔扣除、目标增加和一次成交资格做原子处理；提交后再投影 [NOTI 0x0465](../../../protocol/game/server-to-client/NOTI-0x0465.md) 与相关 ACK。目标余额上限须在扣料之前校验，重复、并发、断线和事务失败均不能再次扣费或部分扣料。

## 独立自动验证

- 对两个 A21 b1 PE 比对 18 段指令，核对 `0x02E8` 的重置与生成、`0x02E9` 的字段读取、三步请求构包及回执的状态变更。使用仓内 `PvfProbe` 直接读取 dev 与 upstream 两份归档中的 `Etc/EpicPieceShop.etc`、`npc/npc.lst` 的 `1130` 条目及对应 NPC 定义，两份结果一致。档案哈希见 [0x02E8](../../../protocol/game/server-to-client/NOTI-0x02E8.md)。
- `dotnet test Server/86JP.Server.slnx -m:3 --filter 'FullyQualifiedName~EpicCraft|FullyQualifiedName~EpicBook|FullyQualifiedName~SecretShop'` 使用只读 dev PVF 与工作树内的临时目录，40 项通过、0 失败、0 跳过。覆盖既有图鉴事务和金币秘密商店，新的兑换端到端验证仍待实现。未使用玩家数据库或开启测试服。

## 待实机取证与验收

固定出场、目标和候选的隔离采样已覆盖单人商人交互、付费换料与碎片成交。[实机记录](Playtest.md)

1. 在具备碎片商人行为的 A21 参照环境，角色先解锁同一张普通深渊地图，分别走无深渊、主动邀请函、组队随机深渊。随机房正样本可参照 [#140 的暗黑圣战 73](../a21-issue-140/evidence-and-acceptance.md)，该记录只验证了本服随机深渊投影。用带 selector 的双向日志同时记录深渊怪物组结束、房间清场、全图结算、`NOTI 0x02E8`、NPC 出现及可点时点。自然样本缺少出现帧时记作未观察到。概率分母仍须可信的服务端规则或原始配置证据。
2. 对出现过的场次记录 NPC 菜单，选图鉴目标并确认。比对装备 ID 和碎片 ID、`0x032E`、ACK 和 `0x02E9`。用不同装备类型和等级的目标核对五格候选，记录下架装备、已持有数量及付费换料是否改变候选来源。验证关窗重开、离房回房时目标、列表与次数的恢复。
3. 在可控样本分别验证正常换料、金币不足、次数耗尽、少一种材料和正常成交。记录双方帧序、金币与五种材料的绝对余额、目标增加、完成窗、重复确认与重登余额，核对失败确实无资产变化。用双人样本核对出场范围、各自选项和通道门锁定及解除时点。
