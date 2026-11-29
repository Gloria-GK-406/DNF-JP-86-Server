# NOTI `0x013A` `ANSWER_REMATCH`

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
| Type | `0x013A` | 同上 |
| 名称 | `ANSWER_REMATCH` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 3   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 8]` |
| 1 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 8]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x02340970` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x013A）

**ClientStatic / Confirmed**。RVA `0x02340987/0x02340990` 分别消费偏移 0 的 `u8` 和偏移 1 的 `u16`。RVA `0x021D5DF0 → 0x00863840` 用二字节值查当前房间玩家，只接受状态值 `0–2`。RVA `0x008636B0` 以日文 `0x4B50` 显示值 `2` 的申请再战，以 `0x4B51` 显示值 `0/1` 的离场并禁用选择。窗口未开时缓存名字与值。

**ClientStatic / High**。阶段 `0x15` 由 RVA `0x021E041A–0x021E043C` 打开 `0x134`，工厂 `0x01FC12D4` 加载 `UI/PVP/Fair/Rematch.xui`。RVA `0x021DD3A0` 在频道判断汇合后把 `0x15` 加入跳过集合。计时及 [NOTI `0x013D`](NOTI-0x013D.md#a21-静态复核s2c-noti-0x013d) 调同一推进函数，会绕过集合中的阶段。再战窗需要能够覆盖默认跳过集合的模式。NOTI `0x013F` 给剩余次数，CMD `0x016F` 提交选择。具体启用模式与原生发帧待证。

**WireCaptured / CurrentImplementation**。已核 CH60、CH68、CH81 中各有 `10/16/6` 帧 NOTI `0x002F`，均未见 `0x013A/0x013D/0x013F` 通知或 `0x016F` 请求。普通匹配已验回大厅重新排队，自由房已验返回原房。该抓包无法证明本地阶段 `0x15` 是否曾显示。

登记 A21 RVA 镜像基址 `0x00400000`，SHA-256 `aaae24216e0e260afa528445775e767d104f658fd68fdad21ec7bb601b9c8a3d`。上游日文 `dstr.dat FILE/104` 所在文件 SHA-256 `60e9857773831b341bae0d490fcaeaf0af184b9776717e2fcf293e1bc7f92f10`。
