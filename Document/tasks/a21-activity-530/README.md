# #530 适正地下城通关活动首版

玩家从活动日历查看门槛，通关符合等级的普通地下城，达到档位后从角色邮箱领取奖励。活动在 GM 后台单独配置有效期并启用，默认关闭。 [Issue #530](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/530)

## 玩法依据与候选规则

2015 年 1 月日服活动通过通知栏进入活动窗口，按适正通关次数领奖，排除塔、祭坛和遗忘之地，并在活动中途统一清零。2015 年 3 月的另一档活动按角色累计，部分达标奖通过邮件发放。保留了同年的活动时间记录和公告中的实际玩法说明，未找到能识别 #530 专用协议的同期实录。 [1 月活动公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=5791) · [3 月活动公告](https://arad.nexon.co.jp/news/update_view.aspx?no=5957) · [玩家年表](https://araarado.blog9.fc2.com/blog-entry-945.html)

本服采用角色级进度和邮件路径，参考 A21 PVF 的等级 17、六次量级以及 DSTR 的日切提示。台服 70 的角色计数与日服公告的角色计数提供语义对照。ServerS4A21 的签到计数各归签到领域。A21 原生条件窗口、同号异族和不同期的奖表关系见[原生证据](evidence-and-acceptance.md)。

| 项目 | 首版规则 |
| --- | --- |
| 入口 | GM 活动类型 `recommended-clear`，本服活动 ID `29530`。开放期间日历说明显示档次和邮箱领取方式。 |
| 资格 | 等级至少 17，用结算经验发放前的角色等级匹配 `DungeonRecommendation`。仅已开放清图结果、结算成功、参加该场通关的角色计入。有疲劳制的普通副本可计入，练习、专用副本和排除图不计。额外排除默认含南部溪谷 `100`。 |
| 进度 | 按期次、角色、游戏日累计，角色与副本实例组合去重。成功结算时刻确定游戏日，采用服务器 `Game:DailyResetTime`，默认 UTC+8 06:00。当日最高档达成后停止继续记录。 |
| 奖励 | 通关第 1、3、6 次分别寄送 `2660671` 闪亮的雷米援助 3、5、10 个。每档一封，玩家在邮箱取件。奖励事件与通关计数同事务，邮件投递独立重试。停用后停止产生新奖励，已达标待投递的邮件继续处理。 |

`29530`、日常档位与奖励数量均为本服候选参数。打开日历不用专用事件窗口链接。A21 `0x0103`、`0x00EA`、`0x02CD`、`0x0310` 保留在原生取证范围。

本候选未使用活动 NPC，按[城镇活动 NPC 显隐规范](../../TownEventNpcVisibility.md) 保留现有城镇放置。活动入口和显示由既有 GM 活动日历投影控制。奖励使用现行统一 `GrantByMailAsync`，只有邮件和附件数量完整写入才完成可靠投递。

## 本地配置和演练

1. 用本工作树的 Release Host 和独立临时数据库建立测试环境。使用旧库副本时，先对副本运行 `dotnet run --project Tool/DbMigrate -- <副本路径>`，升级至该分支的 v89。独立设置 `Database:Path`、监听端口和日志目录，PVF 使用同版 ClientStore 的 dev 挂载。 [构建与运行](../../BuildAndTest.md)
2. GM 后台打开 **活动管理 → 适正地下城通关活动**。填写覆盖当前时间的有效期，保存后启用。默认规则可直接演练。需调整时在测试 Host 配置中设置下方 `RecommendedClear` 节点并重启。首次启用冻结规则，已启用过的期次使用其冻结规则，新参数在新期次启用时生效。
3. A21 进城，打开活动日历，确认该活动显示 `1、3、6` 档与邮箱说明。用已解锁能源中心的 86 级角色，进入克雷发电站普通地图 `101`，完成一局并走到结算页，再回城检查邮件提醒。dev PVF 的世界地图包含 `101`，其最低进入等级 79、基础等级 82，该角色符合本服推荐范围。
4. 在邮箱打开标题带“1次”的奖励，取出附件，确认背包增加 `2660671×3`。再次取同一附件应被拒绝。继续完成合格图，到第 3、6 局分别收到 `×5`、`×10`。第 2、4、5、7 局不新增活动邮件。启动练习或进图后退出时无奖励。同账号另一角色从首档重新累计。
5. 临近日切时用已达最高档的角色清图。06:00 前没有新奖，06:00 后第一局重新收到首档。停用活动后确认日历条目移除，已收到的邮件仍可正常领取，之后的清图不产生新奖。

```json
{
  "RecommendedClear": {
    "MinimumLevel": 17,
    "ExcludedDungeonIds": [100],
    "Tiers": [
      { "Clears": 1, "ItemId": 2660671, "Count": 3 },
      { "Clears": 3, "ItemId": 2660671, "Count": 5 },
      { "Clears": 6, "ItemId": 2660671, "Count": 10 }
    ]
  }
}
```

## 自动验证

```powershell
dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --filter 'FullyQualifiedName~RecommendedClearHostTests|FullyQualifiedName~ManagedEventBaselineTests|FullyQualifiedName~ManagedEventTypeManifestTests'
dotnet test Tool/DbMigrate.Tests -c Release
```

隔离测试使用真实活动 GM 接口、通关结果 CMD、SQLite、可靠投递及邮箱取件 CMD，副本和物品内容来自测试夹具。验证覆盖关停、适正与排除、未清图和练习、同一结果重复提交、去重账本、三档投递、同账号换角、重登、日切及失败重试。用户已确认本服候选实机表现符合预期，见[实机验收](user-test.md)。

首版曾通过解决方案 `Category=Unit` 的 3,006 项、迁移工具的 88 项和 GM 前端的 202 项测试，GM 前端生产构建通过。
