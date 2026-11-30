# CMD `0x03FB` `CHECK_MOVE_TO_PARTNER`

## A21 接收（ClientStatic）

handler RVA `00893830` 检查分发器第二参数。通用 CMD 结果字节为 1 时，RVA `00893880` 从该字节之后复制固定 22 字节，因此下表包含通用结果字节的线上正文共 23 字节。

| 正文偏移 | 类型 | 含义与依据 |
|---:|---|---|
| 0 | u8 | CMD 通用结果字节。给 handler 提供继续处理的条件 |
| 1 | i32 LE | 类型状态。非零直接返回 |
| 5 | i16 LE | 频道号。非零，RVA `00893959` 与当前频道比较 |
| 7 | 4 bytes | 已复制，定向函数内无消费。语义未知 |
| 11 | u32 LE | 配偶 town。用于查找城镇，0 走不可用窗口 |
| 15 | u32 LE | 配偶 area。与 town 一起用于查找区域 |
| 19 | i16 LE | 原生确认上下文中的第一坐标 |
| 21 | i16 LE | 原生确认上下文中的第二坐标 |

RVA `00893ABA..00893ADA` 将 area、town 及两个**符号扩展**的坐标分别写入窗体 +0x24/+0x28/+0x2C/+0x30，确认后由 [C2S 03FC](../client-to-server/0x03FC.md) 发回。RVA `00893B10` 在频道或 town 为 0 时弹出 `0x11D0C`。结构及分支 Confirmed，位置字段解释 High。

证据镜像 SHA-256 `6BD2746DA3858E6F29B3E2D386AF4938056269BAD6C9FFF9455E133E7D953507`，参见[定向反汇编](../../../Document/outputs/marriage-housing-20261018/a21/handlers-disassembly.txt)。

## CurrentImplementation

成功回复精确 23B。未知的四字节填零。拒绝仍置公共结果字节为 1，并使用原生频道／town 为零的提示分支。响应只交付发起者，身份来自服务端已有婚姻关系。

## A21 实机观察（ClientVerified）

2026-11-30 用户实测确认不可传送时客户端会显示提示。提示文字、各拒绝条件与回包字段仍待逐项记录。[双端实机结果](../../../Document/tasks/a21-issue-421/user-test.md#2026-11-30-实机结果)。
