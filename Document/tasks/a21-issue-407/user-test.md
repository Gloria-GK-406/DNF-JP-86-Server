---
kind: rks-verification
decision: manual_required
---

# #407 A21 实机验收

普通频道的修改、重登与恢复默认已获 A21 实机确认，用户同意进入 PR 流程。[任务契约](TaskContract.md) · [修改协议](../../../protocol/game/client-to-server/0x014B.md) · [恢复默认协议](../../../protocol/game/client-to-server/0x014C.md)

## 2026-11-29 实机结果

Client-86 连接候选服，在 CH11 使用解锁了两套技能页的 `Skill407`。用户确认自定义指令在正常退出并重登后保留，随后确认恢复默认表现符合预期。

| 操作 | 客户端、服务器及存储证据 |
|---|---|
| 修改与重登 | 13:46:23 和 13:46:46 服务端分别发出 `01/014B` 成功回执，帧长 16 字节。13:50:31 重登后发出 `00/0013`，帧长 99 字节。用户确认重登结果符合预期。 |
| 恢复默认与页隔离 | 13:51:33 服务端发出 `01/014C` 成功回执，帧长 16 字节。随后只读核对测试库，第 1 页格挡及鬼斩的覆盖值均为 NULL，第 2 页鬼斩的覆盖值仍为 `01 04`。两页中的格挡和鬼斩仍是 1 级，槽位分别为 3 和 1。 |
| 鬼斩默认提示 | 客户端显示 `↑&Z`。实测客户端的 `skill/Swordman/HardAttack.skl` 定义 `(UP) & (SKILL)`，提示为按住上方向键后按 Z，用户确认符合预期。 |

实际玩家操作、服务端发送日志和测试库分别提供界面、帧身份及存储证据。原生双向帧原文、技能实际发动、决斗候场和跨角色／账号键位的客户端差分仍待补充。账户键位和决斗配置隔离已由自动验证覆盖。

## 自动验证

- PR #427 审核后，按键序列校验移入 `ICharacterSkillRuleService`。按下列命令重新验证，Release 构建为 0 警告、0 错误。Unit 分类及本任务选定回归共 2,327 项通过，0 失败、0 跳过。筛选覆盖技能指令、技能学习与 PVF 技能定义。
- [应用测试](../../../Server/tests/Dfo.Server.Application.Tests/Characters/SkillCommandCustomizationTests.cs)覆盖批量提交、提交后回执、非法及重复技能、错长度和错按键、末条写入失败回滚、排队连续操作与陈旧帧，以及 SQLite 重开后的技能页、其他角色和账号键位隔离。
- [TCP 测试](../../../Server/tests/Dfo.Server.Networking.Tests/Integration/SkillCommandCustomizationWireTests.cs)使用当前 dev PVF、独立 SQLite 和空闲监听端口。覆盖普通频道、两页独立保存、第 2 页恢复、选角前拒绝、正常退出后重登和 `SKILLINFO` 原始指令字节。
- 协议全仓对账脚本仍基于旧式常量和编码器表达式，基线已无法识别枚举型注册。按 `NetworkMessages.cs` 和新注册补齐本任务的解析输入后，核实四个 CMD 方向项及其页面链接。

```powershell
$env:PVF_ARCHIVE_PATH = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
dotnet build Server/86JP.Server.slnx -c Release --nologo -m:2
dotnet test Server/86JP.Server.slnx -c Release --no-build --nologo -m:2 --filter 'Category=Unit|FullyQualifiedName~SkillCommandCustomization|FullyQualifiedName~SkillLearningIntegrationTests|FullyQualifiedName~CharacterSkillLearningTests|FullyQualifiedName~PvfSkillPointTypedReadingTests'
```

## 补测准备

在授权的测试时间准备可跟踪双向帧的 A21 客户端和对应构建。使用一个有两套解锁技能页的角色，每页至少有两个允许编辑指令的已学主动技能。选一个两页共有的技能 A 和另一个技能 B。预先记录两页的指令、技能栏位置、技能等级和账号键位。同账号准备另一角色作对照。

## 操作与预期

| 顺序 | 操作 | 预期及应取证据 |
|---:|---|---|
| 1 | 进普通频道城镇，在技能窗口选择指令编辑。第 1 页给 A 设置可区分的指令，提交。 | 捕获 CMD `01/014B` 请求和成功回执。打开技能窗口确认新指令，进练习场或普通地下城验证新组合能发动技能。 |
| 2 | 回城，在第 1 页修改 A、B 后一次提交，再立即单独改 A 并提交。 | 对照一条、多条请求的条数、技能 ID、指令长度及字节。两次分别回执，A 使用最后一次指令，B 保留该次对 B 的设置。 |
| 3 | 切第 2 页，为同一个 A 保存可区分的指令。切回第 1 页再切第 2 页。 | 记录两页显示和实际发动。预期两页各自保留，技能栏位置与等级一致。 |
| 4 | 停在第 2 页，使用指令编辑界面的「全部恢复默认」，重复一次。 | 捕获服务端入站空正文和 `01/014C` 回执。第 2 页当前技能指令还原，技能栏、学习等级和 SP/TP 保留。切回第 1 页，核对 A、B 仍使用原自定义指令。 |
| 5 | 通过游戏菜单正常退出，同账号重登原角色。 | 采集 NOTI `00/0013`，核对第 1 页有覆盖、第 2 页为空覆盖。复查界面和实际发动，核对账号键位。 |
| 6 | 同账号切换另一角色，再回原角色。 | 另一角色的技能指令独立。账号键位保持此前设置。 |
| 7 | 在传统决斗频道（如 CH50）候场选同一角色，设置独立指令、切页、重登并恢复默认。最后回普通频道。 | 对照两组的 `0x014B/0x014C`、入场 `0x0013`、客户端显示与发动。决斗恢复默认只影响决斗活动页，普通频道保留第 1 页的自定义值。另记录匹配频道是否提供原生编辑入口。 |
| 8 | 若原生界面允许制造失败，记录操作和弹窗，例如对不可编辑的技能尝试提交。 | 已学数据、指令、栏位无变化。无法从界面触发非法包时，以隔离自动验证覆盖服务端拒绝，原生失败文案继续待取证。 |

同步记录角色、频道、页号、操作时间和客户端构建。空正文可能被客户端跟踪器省略，用服务器入站帧日志核对重置。将双向帧原文、`SKILLINFO` 差分和对应界面结果一起归档，区分 WireCaptured 与 ClientVerified。
