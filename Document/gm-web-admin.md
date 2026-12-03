# GM Web 管理后台

完整功能已包含查询、官方邮件和三币发放。按 [最终验收表](gm-acceptance-list.md) 接手；标准候选构建与发布资源检查见 [server-ci-release.md](server-ci-release.md)。本机已部署邮件附件配置版本，运行与恢复信息见 [部署记录](deployments/gm-mail-attachments-20261002.md)；真实 A21 验收边界仍按验收表保留。

开发分支基于 0.2.0。当前提供独立 HTTP 模块、中文管理员登录、按权限显示的导航、分页审计、服务概览与全服账号/角色查询，并支持官方邮件和按实际账号发放三种点券。模块说明见 [官方邮件](gm-official-mail.md) 与 [点券发放](gm-cera-grants.md)。

## 构建与启动

```powershell
cd Web/gm-admin
npm ci
npm run build
cd ../..
dotnet build Server/86JP.Server.slnx -c Release
dotnet run --project Server/src/Dfo.Server.Host -c Release --no-build -- --GmWeb:Enabled=true --GmWeb:ListenUrl=http://127.0.0.1:18081
```

访问 `http://127.0.0.1:18081/gm/`。前端开发模式 `npm run dev`，Vite 将 `/api/gm` 与 `/api/player` 转发至本机 18081；开发者修改实际后端监听地址时同步修改代理目标。

`GmWeb:Enabled` 默认 false，`GmWeb:ListenUrl` 默认本机 18081。与 `LauncherAuth:*`、`Networking:*` 开关独立；全部 HTTP 关闭时不启动 Kestrel。启用多个 HTTP 功能时使用不同端口，功能路由只在各自端口提供。Host 与各模块共享同一容器、运行态和数据库。

前端先构建，再执行 dotnet build/publish；Host 项目把 `Web/gm-admin/dist` 复制到输出/发布目录的 `wwwroot/gm`。服务运行不需要 Node。没有前端资源时，页面返回 503；缺失 assets 返回 404，未知 API 不会返回 SPA。

## 界面

左侧深色导轨按「运营 / 游戏配置 / 审计」分组，只显示当前权限可用的页面，底部显示游戏服务状态、频道与游戏端口、PVF 摘要和版本（取自 `server-info`）。顶栏有全局搜索（Ctrl K，跳到账号与角色）、待确认发放提醒、外观（跟随系统 / 浅色 / 深色，青绿 / 靛蓝 / 琥珀铜 / 樱绯四套色系，只存本浏览器）和会话信息。宽度小于 900px 时导轨收进抽屉。

| 路径 | 页面 | 权限 |
|---|---|---|
| `/gm/` | 服务概览：关键数字；频道在线（按人数排序）、活动排期、需要处理（拒绝 / 回滚审计按操作与结果合并成组，可展开明细、单组或全部标为已读，已读只记在本浏览器）、最近操作。这两块只取管理员的审计记录（`actor=gm`），玩家记录只在「操作记录」页查看。每块默认 5 行，可展开 / 收起并记住状态；结果未确认的发放以红色横幅固定在顶部 | QueryPlayers（排期需全部权限，审计部分需 ViewAudit） |
| `/gm/players` | 账号与角色：列表 + 右侧详情；输入纯数字按 ID 查，否则按姓名 / 登录名字面搜索；可勾选账号批量发点券 | QueryPlayers |
| `/gm/grants` | 发放：邮件记录、点券记录、邮件模板、草稿，以及待确认发放的「查询原编号 / 按原内容安全重试」 | SendMail 或 GrantCera |
| `/gm/grants/mail`、`/gm/grants/cera` | 写邮件 / 发点券三步页面；写邮件右侧是仿游戏「查看邮件」窗口的预览，核对步骤以服务端预览为准 | SendMail / GrantCera |
| `/gm/initialization`、`/gm/daily-refill`、`/gm/events` | 初始化配置、每日补给、活动管理 | 全部权限 |
| `/gm/player-portal` | 玩家后台：总开关与两个子开关（切换即保存，限额取已保存的值）、六项限额（0 = 不限，点保存才提交）、在线会话与踢下线；版本冲突或结果未确认时锁定写入，重新读取后才能继续 | 全部权限 |
| `/gm/operations` | 操作记录，按结果、操作类型和操作者（管理员 / 玩家自助）筛选；玩家记录的操作者显示登录名、"玩家"标记与账号 ID | ViewAudit |

旧地址 `/gm/characters`、`/gm/mail`、`/gm/wallet` 自动跳转到新页面。待确认发放的请求编号与冻结内容仍按管理员保存在 sessionStorage，刷新或换页不丢失、不自动重发；配置类页面遇到版本冲突或结果未确认时锁定写入，重新读取后才能继续。

### 托管活动

活动列表使用 `/api/gm/v1/events`，列表项的 `type` 是后端声明的类型键。
`Web/gm-admin/src/events/activityViews.ts` 按键登记专属标签、参数编辑器和设置页面。
没有专属页面登记时使用通用展示与编辑，包含有效期、配置、启停及修订号冲突提示。
列表项的 `supportsNewSeason` 控制“新建期次”菜单，入口类活动的值为 false。

新增服务端声明后，从仓库根更新前端类型清单并检查差异：

```sh
UPDATE_MANAGED_EVENT_TYPES=1 dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --filter FullyQualifiedName~ManagedEventTypeManifestTests
```

将生成的 `Web/gm-admin/src/events/managed-event-types.json` 与改动一起提交。有专属参数的类型必须登记编辑器。
运行 `cd Web/gm-admin && npm test -- --run` 验证登记、通用页面及类型键分支约束。
服务端接入见 [托管活动开发指南](ManagedEvents.md)。

### 登录与玩家界面

页面启动时先读 `/api/player/v1/auth/status` 与玩家会话：玩家会话有效就进玩家界面（同一浏览器同时有管理员会话时也是玩家优先，玩家退出后若管理员会话仍有效直接回管理台），否则进管理台或登录页。玩家后台开启时登录页有"玩家 / 管理员"切换，默认玩家；关闭（或状态读不到）时只有管理员登录。

| 路径 | 页面 |
|---|---|
| `/gm/player` | 我的账号：点券与代币券余额、角色列表（"发邮件"带上该角色进入发邮件页）、加点券（币种切换、快捷 +1 万 / +10 万 / +100 万、加后预览；设置了每日上限时显示今日已用，按单次与剩余额度拦截） |
| `/gm/player/mail` | 发邮件：收件人只列自己的角色；物品检索内嵌在附件面板（与 GM 邮件同一目录接口与件数规则，装备每件一格、共 10 格，物品只带 ID 与数量）；金币、标题、正文；信件预览（正文留空时显示实际投递的默认正文） |
| `/gm/player/records` | 记录：全部 / 点券 / 邮件，按时间倒序分页 |

- 玩家接口按 `code` 分支：任一请求得到 `portal_closed` 进入"玩家后台已关闭"页（包括总开关关闭时被拒的登出），`unauthenticated` 回登录页；玩家界面每 60 秒重读一次账号，停在页面上也会切换。首次读取账号失败时显示错误消息、HTTP 状态与"重新读取"。
- 子开关关闭时对应表单不可提交；邮件子开关关闭时不请求物品目录、图标包、图标与悬停提示。
- 加点券、发邮件每次提交带新的 `requestId`；结果未确认（`unknown`、无 `code` 的 5xx、网络错误、`outcome` 为 `unknown` / `rolledBack`）时保留原编号与内容并锁定表单（保存在玩家界面这一层，切换页面后回来仍锁定），"用原编号重试"按原内容重发，"放弃"清除；明确被拒后下次提交换新编号。`reminder: "failed"` 与重放都按成功显示。
- 宽度 ≤ 900px 时左侧导轨换成底部标签（账号 / 发邮件 / 记录）。

## 管理员首次初始化

管理员与玩家账号独立。首次启动从部署环境配置 `GmWeb:Bootstrap:LoginName`、`GmWeb:Bootstrap:Password`，环境变量对应 `GmWeb__Bootstrap__LoginName`、`GmWeb__Bootstrap__Password`。用户名为 1–64 个 ASCII 字母、数字、点、下划线或短横线；密码 12–256 字符。使用部署秘密注入，避免把密码放在命令行、仓库配置文件或终端历史中。

可选 `GmWeb:Bootstrap:Permissions` 支持逗号分隔 `QueryPlayers,SendMail,GrantCera,ViewAudit`，默认全部。权限分别控制玩家查询、官方邮件、点券发放、全局审计查看；邮件与点券各自提供窄目标选择和个人成功收据，无需附加玩家查询或全局审计权限。已有管理员时 bootstrap 不改变其密码、启用状态和权限。未配置、缺项或无效配置不会阻止 GM 启动，但不会创建管理员；页面显示初始化提示。

会话保持最多 8 小时，服务重启后仍可恢复；退出会撤销旧 Cookie，禁用管理员或改变权限在下一请求生效。数据库只保留密码散列与会话秘密的 SHA-256 摘要。首次初始化后可移除 bootstrap 密码环境变量；后续多管理员或密码管理界面不在当前模块内。

## 访问与审计

默认本机 HTTP；远程管理使用 HTTPS：直接用 Kestrel 的标准证书配置，或放在受信反向代理之后。远程明文管理请求被拒绝；来源是本机回环时视为安全连接。

受信代理由 `GmWeb:TrustedProxies` 配置（IP 列表：JSON 数组，或逗号分隔的单个值；默认空）。每项必须是单个 IP，主机名、网段、端口、作用域与 `0.0.0.0`/`::` 都使启动失败，错误信息含该配置项名；`::ffff:a.b.c.d` 与 `a.b.c.d` 视为同一地址。

- 为空时不信任任何 `X-Forwarded-*`/`Forwarded`，一律按实际连接判断。
- 非空时，只有直连地址在列表中的后台请求，才采用 `X-Forwarded-For` 的最近一跳与 `X-Forwarded-Proto`（只读一层）。解析结果用于 HTTPS 判断、同源检查、会话 Cookie 的 `Secure` 与登录失败限流；其余来源伪造的转发头不起作用。
- 代理须保留 `Host`，并改写（而不是透传）这两个头。只带 `X-Forwarded-For`、不带协议头的远程请求按明文处理并被拒；代理自身不带转发头的本机请求视为本机。
- 转发处理只作用于后台监听端口。启动器网关接口按 [gate 接口](GateApi.md) 的规则取客户端 IP，不受该配置影响。

后台监听端口上的 `/api/gm/v1` 与 `/api/player/v1` 经过同一个访问边界：端口限定、HTTPS 规则、同源检查与防伪令牌是同一段代码，身份按前缀分开——GM 前缀只认 `Dfo.Gm.Session`，玩家前缀只认 `Dfo.Player.Session`，一方的会话在另一方的接口上一律按未登录拒绝。

登录和所有状态写入使用 `X-GM-CSRF` 防护令牌，前端自动取得并提交。令牌来自 `/api/gm/v1/auth/csrf`，与浏览器 Cookie 和当前管理身份匹配；切换身份或重启服务后重新取得。跨站来源及无效令牌返回 403。CSRF 使用进程临时保护密钥，不写操作系统用户默认密钥目录；重启后 GM 会话仍在，旧 CSRF 需刷新。

GM 登录与玩家登录各有一个限流实例，互不计数（包括来源槽位被占满时）。同来源、同登录名在 15 分钟失败 5 次后限流；同来源累计失败 20 次也限流，防止换登录名绕过。限流窗口与容量有边界，返回 429。登录失败提示不区分账号是否存在。

登录成功、凭据失败、正常退出均写审计，审计页显示时间、操作、管理员、对象、结果和操作编号。`GET /api/gm/v1/audit` 除 `page`/`pageSize` 外还接受 `outcome`（`attention` = 除 Succeeded 以外的全部，或 `Succeeded|Rejected|RolledBack|Unknown` 之一）与 `action`（精确操作键：ChangeDailyRefill、ChangeEvent、ChangeJoustParameters、EditMailTemplate、GrantCera、Login、Logout、SaveInitialization、SaveMailDraft、SendOfficialMail、SetJoustChampion、PlayerLogin、PlayerLogout、PlayerGrantCera、PlayerSendMail、ChangePlayerPortal、KickPlayerSessions）与 `actor`（`gm` 或 `player`）；每条记录带 `actorKind` 与 `accountId`，迁移前的记录为 `gm`。玩家记录的操作者名称为账号登录名并带账号 ID；失败登录只在所交登录名对应现有账号时记录该账号，否则记为"（未记录的登录名）"且不带账号，提交的密码从不记录。筛选在 SQLite 查询内完成，`total` 为筛选后的总数。未知取值或重复参数返回 400 `{ message }`。官方邮件与点券的资产变更、成功收据和成功审计共同提交或回滚，拒绝、已确认回滚和未知状态分开记录。匿名私有请求返回 401，权限不足返回 403，分页参数不合法返回 400。

运行的客户端、PVF 和现有游戏服务不受当前隔离构建影响。验证使用临时数据库；本文件的启动示例面向独立部署，验证时须显式传入独立 `Database:Path`。

## 玩家自助后台

玩家用游戏账号登录同一个页面，只能读写自己的账号（#329）。

经反向代理对外开放玩家后台之前，必须先配置 `GmWeb:TrustedProxies`（见「访问与审计」），地址要与代理实际连入的地址一致：代理从 `::1` 回源时写 `::1`，从 `127.0.0.1` 回源时写 `127.0.0.1`。未配置时所有玩家共用代理这一个来源，玩家登录失败限流会把全体玩家一起锁住（#305）。部署前还要核对反向代理对 `/api/player/*` 的 `Origin` 处理：代理如果只对 `/api/gm*` 拦截外站 `Origin` 并去掉该头，玩家接口的 `Origin` 会原样到达服务端，同源检查改用受信代理解析出的协议与 `Host` 比对，任一不符（例如未配置受信代理时协议仍是 http）玩家的登录与写请求都会被拒为 `forbidden`。

接口在 `/api/player/v1`，失败一律为 `{ message, code }`，前端只按 `code` 分支：`portal_closed`（403，玩家后台已关闭）、`feature_disabled`（403）、`unauthenticated`（401，无会话、过期、被踢；登录凭据错误也用它，账号存在与否回答相同）、`not_found`（404）、`limit_exceeded`（409）、`request_conflict`（409）、`invalid`（400）、`rate_limited`（429）、`forbidden`（403，需要 HTTPS、跨站或防伪令牌无效）、`unknown`（500）。

- 公开：`GET auth/status` → `{ enabled }`（总开关关闭时也应答，登录页据此决定是否显示玩家选项）、`GET auth/csrf`、`POST auth/login`（`{ loginName, password }`，与启动器同一套凭据规则，不改写密码记录）。
- 需玩家会话：`POST auth/logout`、`GET auth/session`、`GET me`（自己的登录名、点券与代币券余额、未删除角色的 ID / 名字 / 职业 / 等级 / 是否在线，以及两个子开关、六项限额与今日用量）。
- 总开关关闭时，除 `auth/status` 外的玩家接口先于会话判断一律返回 `portal_closed`；关闭的同时所有玩家会话失效。开关、会话与限额在执行器内的命令事务中再判一次，判定与写入不会被其它请求插入。
- 加点券 `POST cera/grant`：请求体 `{ requestId, currency, amount }`（`requestId` 为非空 UUID；`currency` 只认 `Cera` / `TokenCera`，区分大小写；`amount` 1..2147483647；不接受未声明字段，账号只取自会话）。命令内依次判定写意图、总开关、会话、重放、点券子开关、单次与每日限额，再按 GM 发点券的钱包规则入账。同一账号同一编号同内容只入账一次，重试返回原回执（`replayed: true`），先于子开关与限额判定，所以额度用完或子开关关闭后重试仍返回原结果；同编号不同内容为 `request_conflict`。每日限额只计成功的操作，点券与代币券各自计数，按服务端日切（`Game:DailyResetTime`）换日。成功返回 `{ receipt, replayed, reminder }`，`reminder` 为 `attempted` / `offline` / `failed`（提醒失败不影响已提交的入账）。写操作的失败在 `code` 之外带 `outcome`：`rejected`（未提交）、`rolledBack`、`unknown`（结果未确认，用原编号重试）。
- 记录 `GET operations?kind=cera|mail&page=&pageSize=`（`pageSize` 1..100，默认 20）：只含自己账号的成功操作，按时间倒序，返回 `{ items, total, page, pageSize }`；每项是存下的回执原样，公共字段为 `requestId`、`kind`、`committedAt`、`summary`、`result`，点券回执另有 `currency`、`amount`、`before` / `after`（`{ cera, tokenCera }`）；邮件回执另有 `characterId`、`characterName`、`title`、`body`（实际投递的正文）、`items`（`{ itemId, count, name, kind }`）、`gold`、`expiresAt`。查看只受总开关与会话约束，不受子开关约束。
- 发邮件 `POST mail/send`：请求体 `{ requestId, characterId, title, body, items: [{ itemId, count }], gold }`，六个字段都必填、不得为 null，物品只认 `itemId` 与 `count`（装备选项或任何其它字段一律 400 `invalid`），账号只取自会话。正文非空白、有物品或金币 > 0 至少占一样，只有标题不算，这一条在 GM 规则填入默认正文之前判定。命令内依次判定写意图、总开关、会话、内容、重放、邮件子开关、收件角色、单封金币与每日封数，再按 GM 官方邮件的同一套规则与投递代码发出：标题正文长度、附件件数与物品是否可发沿用 GM 规则与拒绝消息，留空正文用 GM 默认正文，装备为固定最上级品质，30 天有效。收件角色不存在、已删除或不属于自己账号时回答完全相同（404 `not_found`"收件角色不存在。"）。重放先于子开关、收件角色与限额判定，所以角色删除、子开关关闭或封数用满后重试原编号仍返回原结果。每日封数只计成功的邮件，与点券分开计数。成功返回 `{ receipt, replayed }`；在线角色的新邮件提醒在提交后由邮箱事件发出，与 GM 邮件相同，重放不再提醒。
- 发信用的物品目录 `GET mail/items`、`GET mail/items/{id}`（查询参数与结果同 GM `mail/items`，选择规则相同，搜得到的就发得出去）、`GET items/icon-pack`、`GET items/{id}/icon`、`GET items/{id}/tooltip`（与 GM 同一图标包与物品说明）：需玩家会话且邮件子开关开启，子开关关闭时为 403 `feature_disabled`。它们在执行器外只读，GM 的同名接口不对玩家开放。
- 审计动作 `PlayerGrantCera` / `PlayerSendMail`：成功记 `Succeeded`；识别出玩家后的拒绝（子开关、限额、编号冲突、不合法、钱包上限、收件角色）记 `Rejected`；存储或规则处理失败及执行器确认回滚记 `RolledBack`；提交未确认记 `Unknown`。总开关关闭、未登录、请求解析失败与重放不写审计。失败记录用命令开始时识别到的账号，不再读会话。邮件审计的对象为 `角色 {id}`。
- 在途上限：每个账号同时最多 2 个在游戏执行器上排队或执行的玩家请求（`auth/logout`、`me`、`cera/grant`、`mail/send`、`operations`）。超出的请求在入队前直接返回 429 `rate_limited`，不执行、不写审计，前端提示"请求过于频繁，请稍后重试"，表单随即解锁；此前"结果未确认"的原编号继续保留。登录（另有失败限流）、`auth/status`、`auth/csrf`、`auth/session` 与物品目录、图标、物品说明不计入。
- 会话 8 小时、不续期，Cookie `Dfo.Player.Session`（`Path=/api/player`、`HttpOnly`、`SameSite=Strict`，`Secure` 随解析后的协议），库中只存 SHA-256。

管理员接口（全权限，与每日补给同级）在 `/api/gm/v1/player-portal`：`GET/POST settings`（总开关、点券与邮件子开关、六项非负限额 0..2147483647，0 = 不限；全新库与迁移库默认关 / 开 / 开 / 全 0；`revision` 为读到的版本，旧版本保存返回 409）、`GET sessions`（有效会话：账号、登录名、登录与到期时间）、`POST sessions/kick`（`{ accountId }`）、`POST sessions/kick-all`，返回 `{ kicked }`。修改设置与踢人写审计。

## 服务信息与物品展示

以下接口只要求已登录（任意权限）：

- `GET /api/gm/v1/server-info` → `{ version, networkEnabled, channelPort, gamePorts, gmPort, pvfSha256 }`。`version` 为程序集版本（去掉 `+提交` 后缀）；端口按 `Networking:*` 配置与网络模块相同的默认值读取，网络关闭时也照配置报告；`pvfSha256` 为服务端实际会打开的 PVF 文件 SHA-256（首次请求时计算并缓存，找不到 PVF 为 null）。
- `GET /api/gm/v1/items/{itemId}/icon`、`GET /api/gm/v1/items/icon-pack`：物品图标，见 [GM 物品图标包](gm-item-icons.md)；配置 `GmWeb:IconPack`，默认 `Data/gm-icons.zip`。
- `GET /api/gm/v1/items/{itemId}/tooltip`：游戏风格 tooltip 所需的静态 PVF 资料，未知 ID 返回 404 `{ message }`。字段：`itemId`、`name`、`rarity`、`category`（equipment/stackable）、`typeName`（如 太刀、布甲 上衣、项链、材料）、`minimumLevel`、`maximumLevel`、`jobs`（null = 全职业；职业名取自 `character/*.chr [growtype name]` 首词，同名按性别加（男）/（女））、`attach`（`[attach type]` 原始键，如 sealing、trade delete）、`periodDays`（`[usable period]`）、`dailyDelete`（`[daily delete item]`）、`stats`（按 PVF 声明顺序的 `{label, value}`，值已格式化：品级区间 `186 ~ 201`、四维 `+15`、速度 `+8.0%`）、`explain`、`flavor`、`durability`、`weight`（kg）、`price`（`[value]`，即出售价）、`stackLimit`。只读模板根部段落，不计算品级/强化/增幅/锻造加成，不含技能与套装；未识别的属性标签直接忽略。`[expiration date]` 绝对期限暂不输出。

## 服务概览与玩家查询

官方邮件编辑、内容模板、明确收件人、原子发放和安全重试见 [GM 官方邮件](gm-official-mail.md)。

`QueryPlayers` 控制概览、账号/角色列表及详情。账号和角色可分别按 ID、登录名/姓名字面子串搜索，角色还可按归属账号筛选；中文、`%`、`_`、引号作为普通文本，不是 SQL 通配符。页面支持仅在线、分页、手动刷新，以及按 ID 打开角色归属账号/账号角色列表。无角色账号可正常显示三币余额。软删除角色保留记录并明确标注。

所有查询使用 `GET /api/gm/v1`：`/overview`、`/accounts`、`/accounts/{accountId}`、`/characters`、`/characters/{characterId}`。列表参数 `page` 默认1（1..1,000,000）、`pageSize` 默认20（1..100）、`q` 最多128字符、`onlineOnly` 为 true/false；账号支持 `accountId`，角色支持 `accountId` 和 `characterId`。条件按 AND 组合；结果按 ID 升序，先筛选再分页，返回 items/total/page/pageSize/sampledAt。详情包含相同事实与采样时间，角色详情是平铺字段并附账号 balances。非法参数400、不存在404、失效401、无权限403；内部失败返回通用中文500并在服务器记录诊断。

在线账号包括已登录但未选角的真实游戏连接，按账号去重；在线角色要求当前有效且已发布的精确入场会话。准备中的角色不计在线。角色当前位置来自位置领域，移动/换区/会话替换后刷新可观察变化；保存位置仅用于离线资料，在线暂时无位置时显示“当前位置不可用”。频道从实际本地监听映射到声明目录；概览频道人数不采用静态 CurrentUsers。无法映射者单独计数。网络启用和游戏就绪分别显示，GM-only 游戏关闭仍可查询资料。

角色姓名以原始 name_bytes 严格 UTF-8 解码；字节缺失或异常显示诊断，异常保留 hex。后台不把历史兼容姓名当成权威姓名，不以显示姓名寻址；实际对象以账号/角色 ID 为准。接口不返回密码散列、玩家票据、连接 ID、IP 或会话秘密。页面把姓名作为文本渲染。查询接口失权时清除整页私有资料，显示无权限；401 才退出管理会话，旧请求不能恢复被清除的资料或权限。

采样反映当前进程的某次观察，不是所有存储/运行态字段的全局原子快照；跨页刷新不冻结名单。界面显示采样时间。本模块仅查询，不创建玩家、不执行选角恢复、不保存位置、不发送通知。

## 隔离页面验收入口

自动测试 `GmPlayerBrowserFixtureTests.ExplicitBrowserFixture` 可显式启动实际构建页面的隔离 Kestrel。只允许在工作区 `artifacts/gm-directory-browser/spec003` 及其 fresh 子目录创建库；已有 test.db 时拒绝启动，不覆盖或删除。默认端口18083，游戏/Launcher均关闭。先完成前端构建及 Host.Tests 构建，再由验收者运行：

```powershell
$env:DNF_GM_BROWSER_FIXTURE = '1'
dotnet test Server/tests/Dfo.Server.Host.Tests/Dfo.Server.Host.Tests.csproj --no-build --filter FullyQualifiedName~GmPlayerBrowserFixtureTests.ExplicitBrowserFixture --logger 'console;verbosity=detailed'
```

访问 `http://127.0.0.1:18083/gm/`，测试管理员 `operator` / `gm-isolated-test-password`（仅此隔离夹具）。种子有45账号、47角色，账号45无角色且点券为 int.MaxValue；角色46姓名为 `中文%_' <b>` 且有删除标记；47姓名字节缺失，48字节无效。在线账号40/41，只有角色40入场，频道11、位置(123,234)；账号41登录未选角。可验收搜索、多页、在线过滤、ID关联、余额、诊断及刷新。

`ready.txt` 表示种子及页面就绪，创建同目录 `stop.txt` 可正常结束，最长10分钟后自动结束。运行结束后移除 DNF_GM_BROWSER_FIXTURE 环境变量，防止普通测试误开夹具；数据库位于 git 忽略的 artifacts，页面截图/观察证据保留在任务验证目录。`DNF_GM_BROWSER_FIXTURE_DIRECTORY` 可指定上述边界内另一 fresh 子目录，`DNF_GM_BROWSER_FIXTURE_VERIFY_ONLY=1` 只启动自检并立即结束。
