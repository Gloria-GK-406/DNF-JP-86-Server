# GM 活动回放差异

表中步骤括号内为 `management.replay.txt` 的行号。比武与周签到各有两步从静默忽略并保存改为拒绝，每次少保存一次，同一回放段的后续修订号按此前少保存的次数递减。表内逐行列出变化的字段。启用、状态和期次变化字段逐行一致。

| 活动 | 步骤 | 改造前 | 改造后 | 理由 |
|---|---|---|---|---|
| unlimited-fatigue | unrelated-drop-rates（13） | 该活动不支持掉落倍率。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| unlimited-fatigue | unrelated-lucky-jobs（14） | 该活动不支持幸运职业设置。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| unlimited-fatigue | enable-with-lucky-jobs（17） | 该活动不支持幸运职业设置。 | 启停操作不能携带配置字段。 | 启停统一拒绝携带配置字段 |
| drop-rate | unrelated-lucky-jobs（34） | 该活动不支持幸运职业设置。 | 掉落倍率必须为键到整数的对象。 | 爆率按倍率对象校验参数 |
| drop-rate | enable-with-lucky-jobs（37） | 该活动不支持幸运职业设置。 | 启停操作不能携带配置字段。 | 启停统一拒绝携带配置字段 |
| lucky-character | unrelated-drop-rates（57） | 该活动不支持掉落倍率。 | 请选择全职业或有效的幸运职业名单。 | 幸运角色按职业设置校验参数 |
| joust | unrelated-drop-rates（81） | ok，revision=3，- | rejected，revision=2，该活动不支持专属参数。 | 此前静默忽略倍率并保存，本次拒绝并取消该次保存 |
| joust | unrelated-lucky-jobs（82） | revision=3，该活动不支持幸运职业设置。 | revision=2，该活动不支持专属参数。 | 无参数活动统一拒绝专属参数。修订号偏移来自 `unrelated-drop-rates` |
| joust | enable-with-config-fields（83） | revision=3 | revision=2 | 修订号偏移来自 `unrelated-drop-rates` |
| joust | enable-with-drop-rates（84） | ok，revision=4，- | rejected，revision=2，启停操作不能携带配置字段。 | 此前静默忽略倍率并保存，本次拒绝并取消该次保存。同时继承 `unrelated-drop-rates` 的修订号偏移 |
| joust | enable-with-lucky-jobs（85） | revision=4，该活动不支持幸运职业设置。 | revision=2，启停操作不能携带配置字段。 | 启停统一拒绝携带配置字段。修订号偏移来自 `unrelated-drop-rates`、`enable-with-drop-rates` |
| joust | unknown（86） | revision=4 | revision=2 | 修订号偏移来自 `unrelated-drop-rates`、`enable-with-drop-rates` |
| joust | disable（87） | revision=5 | revision=3 | 修订号偏移来自 `unrelated-drop-rates`、`enable-with-drop-rates` |
| joust | new-period（88） | revision=6 | revision=4 | 修订号偏移来自 `unrelated-drop-rates`、`enable-with-drop-rates` |
| sao-tower-entrance | unrelated-drop-rates（102） | 该活动不支持掉落倍率。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| sao-tower-entrance | unrelated-lucky-jobs（103） | 该活动不支持幸运职业设置。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| sao-tower-entrance | enable-with-lucky-jobs（106） | 该活动不支持幸运职业设置。 | 启停操作不能携带配置字段。 | 启停统一拒绝携带配置字段 |
| southern-dale-entrance | unrelated-drop-rates（123） | 该活动不支持掉落倍率。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| southern-dale-entrance | unrelated-lucky-jobs（124） | 该活动不支持幸运职业设置。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| southern-dale-entrance | enable-with-lucky-jobs（127） | 该活动不支持幸运职业设置。 | 启停操作不能携带配置字段。 | 启停统一拒绝携带配置字段 |
| sealed-treasure-entrance | unrelated-drop-rates（144） | 该活动不支持掉落倍率。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| sealed-treasure-entrance | unrelated-lucky-jobs（145） | 该活动不支持幸运职业设置。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| sealed-treasure-entrance | enable-with-lucky-jobs（148） | 该活动不支持幸运职业设置。 | 启停操作不能携带配置字段。 | 启停统一拒绝携带配置字段 |
| gold-silver-horn-entrance | unrelated-drop-rates（165） | 该活动不支持掉落倍率。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| gold-silver-horn-entrance | unrelated-lucky-jobs（166） | 该活动不支持幸运职业设置。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| gold-silver-horn-entrance | enable-with-lucky-jobs（169） | 该活动不支持幸运职业设置。 | 启停操作不能携带配置字段。 | 启停统一拒绝携带配置字段 |
| boss-tower-entrance | unrelated-drop-rates（186） | 该活动不支持掉落倍率。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| boss-tower-entrance | unrelated-lucky-jobs（187） | 该活动不支持幸运职业设置。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| boss-tower-entrance | enable-with-lucky-jobs（190） | 该活动不支持幸运职业设置。 | 启停操作不能携带配置字段。 | 启停统一拒绝携带配置字段 |
| guardian-altar-entrance | unrelated-drop-rates（207） | 该活动不支持掉落倍率。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| guardian-altar-entrance | unrelated-lucky-jobs（208） | 该活动不支持幸运职业设置。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| guardian-altar-entrance | enable-with-lucky-jobs（211） | 该活动不支持幸运职业设置。 | 启停操作不能携带配置字段。 | 启停统一拒绝携带配置字段 |
| tau-kingdom-entrance | unrelated-drop-rates（228） | 该活动不支持掉落倍率。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| tau-kingdom-entrance | unrelated-lucky-jobs（229） | 该活动不支持幸运职业设置。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| tau-kingdom-entrance | enable-with-lucky-jobs（232） | 该活动不支持幸运职业设置。 | 启停操作不能携带配置字段。 | 启停统一拒绝携带配置字段 |
| heras-entrance | unrelated-drop-rates（249） | 该活动不支持掉落倍率。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| heras-entrance | unrelated-lucky-jobs（250） | 该活动不支持幸运职业设置。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| heras-entrance | enable-with-lucky-jobs（253） | 该活动不支持幸运职业设置。 | 启停操作不能携带配置字段。 | 启停统一拒绝携带配置字段 |
| guild-red-packet-entrance | unrelated-drop-rates（270） | 该活动不支持掉落倍率。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| guild-red-packet-entrance | unrelated-lucky-jobs（271） | 该活动不支持幸运职业设置。 | 该活动不支持专属参数。 | 无参数活动统一拒绝专属参数 |
| guild-red-packet-entrance | enable-with-lucky-jobs（274） | 该活动不支持幸运职业设置。 | 启停操作不能携带配置字段。 | 启停统一拒绝携带配置字段 |
| weekly-attendance | unrelated-drop-rates（291） | ok，revision=3，- | rejected，revision=2，该活动不支持专属参数。 | 此前静默忽略倍率并保存，本次拒绝并取消该次保存 |
| weekly-attendance | unrelated-lucky-jobs（292） | revision=3，该活动不支持幸运职业设置。 | revision=2，该活动不支持专属参数。 | 无参数活动统一拒绝专属参数。修订号偏移来自 `unrelated-drop-rates` |
| weekly-attendance | enable-with-config-fields（293） | revision=3 | revision=2 | 修订号偏移来自 `unrelated-drop-rates` |
| weekly-attendance | enable-with-drop-rates（294） | ok，revision=4，- | rejected，revision=2，启停操作不能携带配置字段。 | 此前静默忽略倍率并保存，本次拒绝并取消该次保存。同时继承 `unrelated-drop-rates` 的修订号偏移 |
| weekly-attendance | enable-with-lucky-jobs（295） | revision=4，该活动不支持幸运职业设置。 | revision=2，启停操作不能携带配置字段。 | 启停统一拒绝携带配置字段。修订号偏移来自 `unrelated-drop-rates`、`enable-with-drop-rates` |
| weekly-attendance | unknown（296） | revision=4 | revision=2 | 修订号偏移来自 `unrelated-drop-rates`、`enable-with-drop-rates` |
| weekly-attendance | change-period-after-progress（297） | revision=4 | revision=2 | 修订号偏移来自 `unrelated-drop-rates`、`enable-with-drop-rates` |
| weekly-attendance | disable（298） | revision=5 | revision=3 | 修订号偏移来自 `unrelated-drop-rates`、`enable-with-drop-rates` |
| weekly-attendance | new-period（299） | revision=6 | revision=4 | 修订号偏移来自 `unrelated-drop-rates`、`enable-with-drop-rates` |

## 通用配置变更归入框架后的拒绝文案

以下逐行相对 TASK-02 的录制。结果、修订号、启用、状态及期次变化一致。

| 活动或回放段 | 步骤 | 改造前 | 改造后 | 理由 |
|---|---|---|---|---|
| unlimited-fatigue | unknown（18） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未知操作 |
| unlimited-fatigue | new-period（20） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未声明的新建期次操作 |
| drop-rate | unknown（38） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未知操作 |
| drop-rate | new-period（43） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未声明的新建期次操作 |
| lucky-character | unknown（61） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未知操作 |
| lucky-character | new-period（67） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未声明的新建期次操作 |
| sao-tower-entrance | unknown（107） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未知操作 |
| sao-tower-entrance | new-period（109） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未声明的新建期次操作 |
| southern-dale-entrance | unknown（128） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未知操作 |
| southern-dale-entrance | new-period（130） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未声明的新建期次操作 |
| sealed-treasure-entrance | unknown（149） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未知操作 |
| sealed-treasure-entrance | new-period（151） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未声明的新建期次操作 |
| gold-silver-horn-entrance | unknown（170） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未知操作 |
| gold-silver-horn-entrance | new-period（172） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未声明的新建期次操作 |
| boss-tower-entrance | unknown（191） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未知操作 |
| boss-tower-entrance | new-period（193） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未声明的新建期次操作 |
| guardian-altar-entrance | unknown（212） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未知操作 |
| guardian-altar-entrance | new-period（214） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未声明的新建期次操作 |
| tau-kingdom-entrance | unknown（233） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未知操作 |
| tau-kingdom-entrance | new-period（235） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未声明的新建期次操作 |
| heras-entrance | unknown（254） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未知操作 |
| heras-entrance | new-period（256） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未声明的新建期次操作 |
| guild-red-packet-entrance | unknown（275） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未知操作 |
| guild-red-packet-entrance | new-period（277） | 入口活动仅支持配置与启停。 | 未知活动操作。 | 框架统一拒绝未声明的新建期次操作 |
| weekly-attendance | title-with-unpaired-surrogate（290） | 活动展示文案包含无效的 Unicode 字符。 (Parameter 'text') | 活动文案包含无效字符。 | 五个展示字段统一由框架校验 UTF-8，沿用统一文案 |
| joust-pvf-unavailable | enable（302） | 请先配置活动有效期并确认 PVF 可用。 | 活动规则不可用：fixture PVF unavailable | 框架统一报告启用检查失败并保留 PVF 检查给出的原因 |
| validation-joust | enable-before-first-configure（358） | 请先配置活动有效期并确认 PVF 可用。 | 请先配置活动有效期。 | 框架统一报告缺失有效期，当前 PVF 规则可用 |

## GM 页面变化

入口类活动的操作菜单不再显示“新建期次”。仅声明支持新建期次的活动显示该操作。
