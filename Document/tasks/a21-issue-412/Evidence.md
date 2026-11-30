# #412 证据与方案

## A21 原生证据

输入客户端为 `DNFClient-A21-upstream/DNF.exe`，SHA-256 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`。用于静态检查的是 ClientEvidence 的 `dumps/dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin`，SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`。基址 `0x00400000`。只读映射，按已定位的函数窗口流式反汇编。ClientHack `6f40e14` 的 `Docs/a21-protocol/proto-3.md:359–361` 可交叉核对 CMD 消费者入口；详细指令位置和分支写入各协议人工区。

- **ClientStatic / Confirmed**　菜单动作 0x25、0x26、0x27 分别选择加锁、申请和撤销。三路共用 MakeHeader 和 WriteU8、WriteU16、Finalize。三种 CMD 的成功分支分别写实例状态 1、2、1。完成 NOTI 写状态 0。客户端倒计时 setter 将所收 u32 乘 1000 后加当前计时值。
- **ClientStatic / Confirmed**　`00FB` 逐项写已定位对象的状态，只有 state 2 读取秒数。零条目不会逐槽清除旧状态。登录、整理和仓库快照所在列表先具备对象，之后才能应用锁列表。已定位的 CMD 成功回执自己更新状态，所以本分支只在完整库存投影时发锁列表，单次动作不重复刷新倒计时。
- **ClientStatic / Confirmed**　完整库存处理 `00D7C670` 在 `00D7CBD8` 进入列表预处理。容器清理 `012F68D0` 在 `012F6AAF` 释放旧物品对象，`012F6AC4` 清槽，随后 `00D7D462/89` 创建并放回列表对象。交易关闭刷新主背包时，必须在新对象就位后重放实例锁。
- **WireCaptured**　2026-11-30 捕获 `010B`、`010C` 的请求与成功响应，以及重进时非空 `00FB`。取消交易后捕获 `0010 → 000D` 并在客户端采样看到两件装备清零。见[验收记录](Verification.md#2026-11-30-隔离环境实测)。
- **PVF**　参照客户端 `Script.pvf` SHA-256 `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`；当前 dev 档 SHA-256 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。按锁动作名检查路径索引，未找到足以确定延迟时长的对应规则。服务端既有内容分类仍负责装备的实例类别和容器准入。

协议细节见 [010B](../../../protocol/game/client-to-server/0x010B.md)、[010C](../../../protocol/game/client-to-server/0x010C.md)、[010D](../../../protocol/game/client-to-server/0x010D.md)、[00FB](../../../protocol/game/server-to-client/NOTI-0x00FB.md) 与 [00FC](../../../protocol/game/server-to-client/NOTI-0x00FC.md)。

## 参照及证据边界

- **ServerS4A21 参照**　`1870c85860375f7232a022b6b1b98e78cf840e4f` 中 `InventoryHandler.ItemLock.cs` 用同一列表与槽位来解析三路。该版本申请成功紧接 `00FC`，采用即时解锁。
- **第三方 S4A21 v3.3 参照**　`InventoryLockService.TryRequestEquipmentItemUnlock` 保存绝对截止，`EquipmentUnlockConfiguration.DelaySeconds` 定为 259200 秒，`EquipmentUnlockScheduler` 处理到期。该版本可切即时模式。分支采用其 72 小时延迟策略。
- **70Reference**　`Research/1995chen-dnf` 是容器部署树，未找到可直接对照的装备锁源文件。已有台服 70 符号 `CItemLock::CheckItemLock` 记录在 [调用记录](../../outputs/solo-play-priorities-20260929/tw70-direct-calls.txt)，仅作存在性旁证。
- **Unknown**　原生客户端菜单对时装、宠物、称号、公会勋章等边缘类型的显示条件，倒计时的本地化文案，以及用户实际走到期的消息相对顺序，均留待 trace 实机验证。

## CurrentImplementation

- 请求先验选中且入场的精确会话、序号和槽位。领域只接收角色名下真实的持久装备实例。装备操作规则继续查现有实例锁标记，整理锁独立。
- 截止挂在同一个 item UID 上，以 UTC ticks 落库。重复申请保留原截止，撤销只清除待解锁时间。定时器按到期索引读候选，经原有玩法执行器重新核对角色、UID、位置及截止，再同时清除标记和截止。提交后仅对当前会话可见的槽位发 `00FC`。
- 选角恢复先处理该角色已到期实例，再生成锁列表。登录与整理按实例的当前列表、槽和剩余秒数投影。个人仓库移动导致完整列表刷新时，随列表重放适用锁状态。
- 结构迁移 v54→v55 保留原物品核心和旧表。仅把与同一角色、槽位和锁字节吻合的旧倒计时从迁移时刻继续计时。仅有旧位置的孤立行不投影到角色装备。旧账号仓库列表兼容读取。
