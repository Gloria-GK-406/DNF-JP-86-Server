# NOTI `0x00A1` `POWER_WAR_START_TIME`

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
| Type | `0x00A1` | 同上 |
| 名称 | `POWER_WAR_START_TIME` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局已闭合** — 字段序列与宽度由构包/接收指令逐条读出，无分支、无变长原语。

```text
BodyLength = 4
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 4]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 3]` |
| 2 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 2]` |
| 3 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D46E70` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x00A1）

**ClientStatic / Confirmed**。A21 2026-08-22 RVA 镜像 `dnf-dump-20260822-184128-028-16280/DNF-memory-rva.bin`，SHA-256 `9377C89C378751DD49D8B34DE71281B0885E3BEA6B2B00BA7859E30D9C2C0584`，基址 `0x00400000`。

注册 RVA `0x00D5F87E` 指向 `0x00D46E70`。RVA `0x00D46E88/0x00D46E93/0x00D46E9E/0x00D46EA9` 依次读取四个 `u8`，RVA `0x00D46EC2` 将它们传入 `0x01E31720`，目标立即返回。保留四字节消费结论。此路径没有保存数据、定时或更新界面。

**CurrentImplementation（`86259f8a9`）**。本服无此通知。历史命名 `POWER_WAR_START_TIME` 来自上游，历史字段含义与实际发帧仍待旧服记录。
