# NOTI `0x03F5` `ALL_USER_GROWUP`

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
| Type | `0x03F5` | 同上 |
| 名称 | `DRAGON_DUNGEON_CHANNEL_BUFF_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 8   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x28c]` |
| 4 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x288]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D763C0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x03F5）

**ClientStatic / Confirmed**。RVA `0x00D89363–0x00D89374` 注册 `0x00D763C0`。`0x00D76421/2D/46` 读 `u32 buffTierId + u32 weeklyKillOrdinal + dstring slayerName`，正文 `12+N`，正常姓名字节数小于 64，空名本地替代。两份登记镜像相关指令一致。

**ClientStatic / ContentStatic**。`0x0086DF0D–0x0086DF36` 查档并启动本地计时，随后记录次数、姓名，刷新 HUD `3009`。`0x0209B6C6–0x0209B73F` 显示屠龙者的荣耀及人名。外层用 DSTR `72883` 显示纳特拉本周第几次被击杀，文案指向击杀者所在频道，实际发送受众待证。中文两套相同，日文为残缺中文。

**ContentStatic / CurrentImplementation**。两套 `Etc/DungeonEtc/global_DrangonDungeon.etc` 均只列 `3538/3539`，三档物魔攻防各加 50/75/100。已获取主线 `c17afb271` 无本通知，对应恢复图默认关闭，普通巨龙的 [CMD 0x0268](../client-to-server/0x0268.md) 是队伍通关增益卡。ServerS4A21 仅见枚举，归档未定位本号实帧。
