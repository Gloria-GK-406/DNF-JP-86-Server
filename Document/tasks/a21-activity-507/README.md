# #507 A21 地产活动取证

[Issue #507](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/507) 保持开放，开发暂缓。地产活动涉及独立的局内积分、占地、商店、战术道具、计时和结算。掉落、房间状态、奖励及客户端界面均需要活动专属规则，主干交付范围为玩法和协议资料。

## 玩法与版本证据

- 2016 年 9 月 28 日日服活动为最多四人的限时占地。击杀怪物及站上旗台占地会获得局内积分，基地豪夫人售卖战术道具，剩余积分在本局结束时清空，实际占领的地块决定结算奖励。该公告对应 Lv20、每局五分钟的运营期。[Nexon 原公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7611)
- 2016 年 5 月国服玩家记录与体验服报道可交叉核对多人参加、踩旗占地、积分购买战略道具与地块奖励。腾讯原专题目前未能读取正文。[国服原专题](https://dnf.qq.com/cp/a20160505realtor/) · [同期报道](https://www.962.net/wz/149284.html) · [实玩记录](https://dnf.17173.com/content/05102016/092258413_all.shtml)
- 目标 dev PVF 的 SHA-256 为 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。DGN 95 声明 `[real estate]`、`[ignore default dungeon clear]`、免疲劳、多个出生点、限制退出和有敌人时允许移图。DGN 自身的等级门槛字段为 15，`event/realestate/realestate.info` 的活动入场等级写为 17–86，实际检查优先级待验证。
- 同一活动配置写有最多四人、180 秒一局、90 秒发黄金钥匙、100 秒触发监视员机制。DGN 95 的 `event/realestate/dungeon/95.rd` 写有初始 100 PT、普通和特殊地块计分参数及逐格奖励表。单只怪物的积分以及配置参数的精确应用条件待验证。
- 城镇豪夫人 NPC 1080 声明报名、活动信息、商店 1011 和可见事件 225。基地 NPC 1079 对应商店 1010。测试用户看到的商店六件商品与 PVF 的商店 1010 清单吻合。PT 价格取自用户的 A21 实机截图。

| 商品 | PT | PVF 效果摘要 |
| --- | ---: | --- |
| 警报器 | 300 | 其他玩家减速 5 秒 |
| 限行令 | 500 | 其他玩家无法移动 5 秒 |
| 返回卷轴 | 100 | 自己返回基地 |
| 强制遣返 | 300 | 其他玩家返回各自基地 |
| 封条 | 200 | 使其他玩家的一块领地失去归属 |
| 防护罩 | 800 | 抵消一次黄金钥匙的负面效果 |

## A21 协议与测试边界

- 隔离实机已看到豪夫人并点击「进入」。服务端捕获两次空正文 [CMD 0x02C5](../../../protocol/game/client-to-server/0x02C5.md)。客户端静态路径由 [NOTI 0x0297](../../../protocol/game/server-to-client/NOTI-0x0297.md) 触发 [0x000F](../../../protocol/game/client-to-server/0x000F.md#507-地产自动选图) 和 [0x0010](../../../protocol/game/client-to-server/0x0010.md#507-地产自动确认)。本地入场原型的隔离 TCP 已验证 DGN 95 首房可下发。后续实机反馈包含普通掉落异常和 PT 商店界面。
- [NOTI 0x029D](../../../protocol/game/server-to-client/NOTI-0x029D.md) 的 A21 处理器读取 `u32` 数值和 `u16` 成员查找键。另有 [地图状态 0x029A](../../../protocol/game/server-to-client/NOTI-0x029A.md)、[剩余时间 0x029B](../../../protocol/game/server-to-client/NOTI-0x029B.md) 和 [地块结算 0x02A6](../../../protocol/game/server-to-client/NOTI-0x02A6.md) 的客户端定位。完整下行帧序与商店扣点路径仍需实机对照。
- [金币卡 CMD 0x02DF](../../../protocol/game/client-to-server/0x02DF.md) 与 [护盾 CMD 0x04D4](../../../protocol/game/client-to-server/0x04D4.md) 为空正文。[NOTI 0x04AE](../../../protocol/game/server-to-client/NOTI-0x04AE.md) 读取四字节，计数口径与重置规则待差分。
- ServerS4A21 `5ea893b6` 的 `PacketTypesA21.cs` 和 `PacketTypes.cs` 为协议命名的参照。未找到可复用的地产服务端实现。对 70 `df_game_r`（SHA-256 前缀 `CF45F4E8`）的有界符号搜索未发现同玩法流程。

## 后续范围

实际开发需要一套按局管理成员、地块归属、PT、道具与计时的活动状态。通用地下城继续提供加载地图、怪物死亡、移图和回城。活动负责抑制普通掉落、按已确认的击杀和占地加分、处理 PT 购买和道具效果、到期从地块奖励表结算一次。后续实机应核对重复击杀、重复购买、超时与断线能否保持同一局的计分及奖励一致。
