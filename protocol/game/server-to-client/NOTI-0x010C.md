# NOTI `0x010C` `PROPER_DUNGEON_CLEAR_COUNT`

<!-- rks:machine:begin -->

> **本区由静态分析自动生成，重新运行会整体覆盖；请勿手工编辑。**
> 需要修正字段含义时改 `patterns/data/meanings/*.tsv`，需要修正布局请改提取器。
> 本区之外的一切内容属于人工区，重新生成不会触碰。

## 身份

| 项 | 值 | 来源 |
|---|---|---|
| Endpoint | Game | 帧协议基线 |
| Direction | Server → Client | 接收注册表普查 |
| Command 族 | `0x00`（NOTI） | 客户端两张注册表的分表证据 |
| Type | `0x010C` | 同上 |
| 名称 | `PROPER_DUNGEON_CLEAR_COUNT` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局已闭合** — 字段序列与宽度由构包/接收指令逐条读出，无分支、无变长原语。

```text
BodyLength = 2
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 4]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D47760` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x010C）

**ClientStatic / Confirmed**。A21 注册 RVA `0x00D5FA99–0x00D5FAA5`。接收器在 `0x00D4776F` 读 `u16`，零扩展后在 `0x00D4777B` 覆写全局 RVA `0x036390E0` 并返回。所查镜像可执行段内此绝对地址仅直接命中写入，间接读者和 UI 绑定待证。上游同名枚举为 `PROPER_DUNGEON_CLEAR_COUNT`。

**70Reference / Confirmed**。台服 70 ELF SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。清图路径 VA `0x085B0EC0` 对合格角色计数加一，`0x085B0F04` 进入活动条件检查，`0x0833566C` 调 `0x08681820 CUser::SendProperDungeonClearCount`。70 的旧编号是 NOTI `0x010B`，写唯一 short。登录加载、疲劳重置也有发送，计数按 `event_dungeon_clear.charac_no` 持久化。达标时还使用独立活动通知。

**ContentStatic / Unknown**。dev PVF 的 `event/conditioneventchkdungeon.evt` 有 `[apply level] 17` 与地图排除表，`event/conditionevent.evt` 有六档条件和奖励，另有同名 `etc` 资源。dev 日文 DSTR ID `21831/21832/21834` 提及适级地下城活动、EVENT 标记和日切，但未闭合到本通知读者。现行公会贡献、周签到和普通任务走各自投影。S4A21 只见枚举，归档未找到 A21 原帧。

登记 A21 RVA 镜像基址 `0x00400000`，SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`。
