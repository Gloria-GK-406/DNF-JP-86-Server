# CMD `0x01B7` — 武器锻造结果

## 证据等级

- `ClientStatic`：A21 原版 SHA-256 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD` 注册 CMD 响应 RVA `0x0119A040`。解包 b1 SHA-256 `D7618A102251F1DB724F2514C74A4CC855DF26E6A4BC308F8EE9F2397DB0A99A` 的 VA `0x0159A080` 检查通用成功标志；成功分支 `0x0159A0F7–0x0159A161` 顺序读 `u16 materialSlot,u32 remaining,u8 oldLevel,u8 outcome,u8 newLevel,u8 targetList,u16 targetSlot`；失败分支 VA `0x0159A502` 读取错误码。
- `UpstreamReference`：`ServerS4A21/Server/DfoServer/Network/Builders/Inventory/SeparateUpgradeAckBuilder.cs` 成功体 `01,i16 materialSlot,i32 remaining,u8 old,u8 outcome,u8 new,u8 list,i16 slot` 共 13B；`outcome=0` 成功、`1` 概率失败；业务拒绝 `00,error` 共 2B。A21 静态读取宽度与顺序可容纳该形态，精确字段语义与错误文案仍待实帧。
- `CurrentImplementation`：提交后发送该候选 ACK，并刷新目标装备与材料槽；同序号重复请求不再结算资产。锻造仅改 `GenuineUpgrade`，不改普通强化 `Attribute` 低5位（`ReinforcementLevel`）或独立附魔升级次数 `EnchantUpgradeCount`，不凭 PVF 推断金币费用。

没有 A21 原服响应实帧、GUI 或重登验收；这是 `ClientStatic + UpstreamReference + CurrentImplementation`，不标 `ClientVerified`。参见[人工测试清单](../../../Document/tasks/equipment-development/attempts/spec-005-forging/Human-Test-List.md)。


## 2026-10-01 0.2.0验收边界

普通武器锻造／重登由用户确认通过；客户端过滤非武器不作为服务端非法包实机证据。仅当前variant0。 统一结果与遗留Issue见[版本收口](../../../Document/releases/0.2.0.md)；跨消息编排见[effect流程](../../patterns/flow-item-effects.md)。

## 2026-12-01 固定券、祝福券和便携炉

**WireCaptured + ClientVerified。** 隔离 Host 的 13B ACK 得到真实 A21 界面确认。固定券 `10008378` 使穿戴武器 0→7，祝福券 `2683049` 两次各抽到 3 阶（0→3、6→3），三次的 `outcome` 均为 0。便携炉 `10003912` 从 3 冲 4 时回 `old=3,outcome=1,new=3`，界面保留 3 阶。从 0 冲 1 时回 `old=0,outcome=0,new=1`，用户回选角后再进角色，仍显示锻造 1 阶。每次消耗一件对应道具，金币和强烈的气息余额保持。样本来自[隔离服会话](../../patterns/data/traces/a21-upgrade-consumables-373-20261201.log)，原服响应及幸运锻造结算待证。

**CurrentImplementation + WireCaptured + ClientVerified。** 幸运锻造复用 13B ACK，抽中升一级时 `outcome=0`，概率失败保级时 `outcome=1`。材料槽回显幸运券及剩余量。A21 隔离服 `fdbb213db` 实测 3→3、3→4，每次消耗一张。[实机复测](../../../Document/tasks/a21-upgrade-consumable-373/TaskContract.md#a21-候选结算复测)
