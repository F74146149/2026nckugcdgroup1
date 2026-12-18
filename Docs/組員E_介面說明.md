# 組員 E：經濟、被動技能與 UI 系統：給隊友的介面說明

這份說明列出其他組員要「呼叫什麼」或「監聽什麼」，才能和組員 E 的系統接起來。
所有方法都先檢查 `Instance != null`，這樣場景裡沒有 E 的系統也不會報錯。

---

## 組員 A（玩家）

### 血量：不用改程式

E 的 `PlayerHealthDisplay` 會直接讀 `PlayerController` 現在的兩個欄位：

| 欄位 | 用途 |
|---|---|
| `maxHealth` | 最大血量 |
| `PlayercurrentHealth` | 目前血量 |

它會自動做這些事，**A 不用寫任何程式**：

- 血量變了 → 更新愛心、血條、數字
- 買到加血上限的被動 → 改 `maxHealth`，多出來的那格補滿
- 買到補血道具 → 加到 `PlayercurrentHealth`（滿血時商店不讓玩家買）
- 血量歸零 → 打開失敗畫面

**請 A 注意三件事：**

1. **如果要改這兩個欄位的名稱，先跟 E 說。** E 只要在 Inspector 改名稱就好，不用改程式。
2. 玩家物件的 Tag 要是 **Player**（EnemyController 本來就靠這個 Tag 判斷）。
3. **不要另外接 `PlayerHealing`**，不然補血會補兩次。

### 血量是「格」，不是 100 滴

玩家的血量上限由 E 的 `PlayerStats` 決定（基礎 **3 格**，買被動可以加），進遊戲時會覆蓋 Prefab 上的 100。
所以**敵人的傷害要用「格」來算**：`contactDamage = 1` 就是扣一格。

被打到之後有 **1 秒無敵時間**（`PlayerController.invincibleTime`），期間玩家會閃紅色，
這樣被一群敵人同時碰到也不會一瞬間扣光。

### 碰撞箱

玩家 Prefab 的 Box Collider 2D 是 **0.6 格的圓角方形**（Size 0.1 + Edge Radius 0.25，兩邊各加 0.25），比一格小，才走得過一格寬的空隙。
材質是 `PlayerNoFriction`（沒有摩擦力），貼著牆斜走才不會變慢。敵人的攻擊和子彈也是用這個碰撞箱判斷有沒有打到玩家。

### 移動速度：已經接好（integration）

`PlayerController.CurrentSpeed` = `PlayerSpeed` × 移動速度被動加成 × 地形（站在水裡 × 0.5）。
A 調 `PlayerSpeed` 就是調基本速度，被動能力會照比例加上去。

---

## 組員 B（武器）

### 算傷害（含攻擊力加成與爆擊）

**已經在 `integration` 接好了**：`WeaponHitBox`（刀）和 `ProjectilContoller`（子彈）打到敵人時都會這樣做：

```csharp
float damage = DamageCalculator.Calculate(武器傷害, out bool isCrit); // 套用攻擊力、爆擊
enemy.TakeDamage_E(damage);
HitEffects.EnemyHit(enemy.gameObject, damage, isCrit);              // 敵人瞬間變白 + 跳傷害數字
```

（音效、暴擊停頓和鏡頭震動也在 `HitEffects.EnemyHit` 裡，照上面寫就會自動有。）

`CurrentDamage` 本身沒動，它還是代表武器原本的傷害。**之後新增武器，打到敵人時也照這三行寫。**

計算方式：`最終傷害 = 武器傷害 × 攻擊力倍率`，爆擊時再 × 2（爆擊率預設 5%）。
每打中一隻敵人各自擲一次爆擊，所以一刀砍到三隻，可能只有其中一隻爆擊。
場景裡沒有 `PlayerStats` 時會直接回傳原本的傷害，不會報錯。

子彈碰到 Tag 是 `Wall` 的東西會消失：D 的牆和石頭已經改成 `Wall`，水不會擋子彈。

### 武器圖片 = 攻擊範圍

換武器時，`WeaponHitBox` 會自動：

1. 把圖片縮放成 WeaponData 的 **Weapon Length**（Unity 單位；匕首 1.8、斧頭 2.3、劍 2.5、蓄力刀 2.9）
2. 刀柄放在離玩家中心 0.35 的地方
3. 攻擊範圍改成**圖片的形狀**（照圖片透明度描出來的外框）

武器上的 Collider **會全部關掉**，打到誰是揮劍時用程式掃出來的（`SweepHit`）。
不要再打開它：開著的話，轉滑鼠時劍會一直掃到地上的武器、水和敵人，每次都觸發碰撞事件，遊戲會卡。

所以畫面上刀砍到哪裡，就打得到哪裡。新武器的圖片請做成**橫的、刀柄在左邊**，背景要透明。
想讓某把武器攻擊範圍大一點，就把它的 Weapon Length 調大。

### 揮劍動作（`SwordController`）

平常劍放在瞄準方向**旁邊 80°**，攻擊時從這一邊甩到另一邊。一刀分三段，時間照 AttackData 的 **Duration** 按比例切：

| 階段 | 劍在做什麼 | 打得到嗎 |
|---|---|---|
| 前搖（Windup Ratio 30%） | 往後拉一點蓄力 | 打不到 |
| 揮砍（剩下的 45%） | 一口氣甩到另一邊，甩過頭一點 | **打得到** |
| 後搖（Recovery Ratio 25%） | 收回到另一邊的旁邊 | 打不到 |

- 連擊的下一刀從另一邊甩回來；停手 Combo Reset Duration 秒後，劍回到原本那一邊。
- AttackData 的 Start / End Angle 比 80° 小的話，會至少從一邊的 80° 甩到另一邊的 80°。
- **Attack Speed Multiplier**：2 = 揮兩倍快（三段一起變短）。攻擊速度被動會再乘上去。
- 其他程式想知道現在打不打得到，用 `swordController.IsHitboxActive`；整段攻擊（含前後搖）是 `IsCurrentlyAttacking`。

### 7 種武器（README 的武器種類）

WeaponData 多了 **Attack Type**，`SwordController` 依照它決定怎麼攻擊：

| README | WeaponData | Attack Type | 操作 | 數值 |
|---|---|---|---|---|
| 刀 | `SwordData` | Swing | 點擊揮砍，3 段連擊 | 28 / 32 / 45 |
| 重型刀 | `AxeData` | Swing | 點擊揮砍，慢但痛 | 60 |
| 快速刀 | `DaggerData` | Swing | 點擊揮砍，0.1 秒一刀 | 13～22 |
| 蓄力刀 | `ChargeBladeData` | ChargeSwing | **按住**蓄力（劍往後拉、發光），**放開**揮一刀 | 45，蓄滿 0.65 秒 ×3 = 135 |
| 弓 | `BowData` | ChargeShot | **按住**拉弓，**放開**射箭；蓄不到 30% 射不出去 | 20，蓄滿 0.8 秒 ×2.5 = 50 |
| 弩 | `CrossbowData` | Shot | 點擊直接射，0.6 秒冷卻 | 30 |
| 法器 | `MagicStaffData` | Cast | 點擊在**滑鼠位置**（最遠 7 格）放法陣，0.45 秒後爆炸 | 範圍 1.6 格、45 |

- 弓、弩的箭用槍的子彈 Prefab（`ProjectileController.Launch(方向, 速度, 傷害, 顏色)`），會套用攻擊力、爆擊和打擊特效。
- 法陣是 `MagicCircle`，爆炸時打到範圍內所有敵人。
- 4 張圖片（`Assets/picture/chargeblade.png`、`bow.png`、`crossbow.png`、`staff.png`）是程式畫的像素圖，**可以直接換成美術畫的圖**（一樣橫的、握把在左邊、背景透明）。
- 新增武器：Project 視窗右鍵 → Create → Weapon → Weapon Data，選 Attack Type、填數值（別忘了下面的體力、魔力）。

### 近戰打中敵人：推開一點、站不穩

近戰要冒險靠近，所以打中時有額外的好處（弓、弩、法杖沒有）：

| 武器 | 推開（Push Distance） | 站不穩（Stagger Time） |
|---|---|---|
| 匕首 | 0.4 格 | 0.2 秒 |
| 劍 | 0.7 格 | 0.3 秒 |
| 斧頭 | 1 格 | 0.45 秒 |
| 蓄力刀 | 1.4 格 | 0.6 秒 |

- **站不穩**的敵人不會動、不會攻擊，碰到玩家也不會扣血（`EnemyController.IsStaggered`）。Boss 不受影響。
- 推開的距離不要設太遠，不然連擊的下一刀會打不到（以前是 2.5 格，所以常常揮空）。

### 體力和魔力（`PlayerResources`）

每次攻擊會扣 WeaponData 的 **Stamina Cost** 或 **Mana Cost**，不夠就不能攻擊。左上角的藍條是魔力（MP）、綠條是體力（SP）。

| 武器 | 一次扣 |
|---|---|
| 匕首 / 劍 / 斧頭 / 蓄力刀 | 體力 3.5 / 6 / 12 / 15 |
| 弩 / 弓 | 體力 10 / 10 |
| 法杖 | **魔力 18** |
| E 鍵的槍 | 不用 |

| | 上限 | 每秒回復 | 備註 |
|---|---|---|---|
| 體力 | 100 | 40 | 停手 0.5 秒後全速回；一直攻擊時也會慢慢回（五分之一的速度）；蓄力中不回 |
| 魔力 | 100 | 8 | 一直在回，比較慢 |

- 換到新房間時兩個都補滿。
- 買了攻擊速度被動，每一下扣的體力（和法杖的魔力）會跟著變少（攻擊快 15% → 一下少扣約 13%），所以揮得快也不會更快沒體力。
- 想改武器的消耗：改 `Assets/Data` 裡的 WeaponData。想改上限和回復速度：改 RunSystems 上的 `PlayerStats`。
  攻擊時回多快、停手多久才全速回：`PlayerResources` 的 `regenWhileAttacking`、`staminaRegenDelay`（它是遊戲開始時自動加到玩家身上的，所以直接改程式裡的數字）。
- 自己寫的攻擊要扣體力：先用 `PlayerResources.Instance.CanUse(weaponData)` 問夠不夠，打出去時再 `Spend(weaponData)`。

### 按住左鍵自動攻擊

**點一下攻擊一次；按住超過 0.25 秒才會一直攻擊**（`SwordController` 的 **Hold Delay**，越大越不容易誤觸），連點也一樣可以：

- 劍、斧頭、匕首：一刀接一刀，Combo 照樣累積。
- 弩、法杖：冷卻好了就再射一次。
- 蓄力刀、弓：蓄滿自動放出去，接著再蓄下一次。想早點放就提早放開。
- 放開就停：長按排好的下一刀會取消；長按時自動開始的蓄力，蓄不到四成就放開也會取消（不扣體力）。
- 在商店、暫停選單按按鈕時按著不放，回到遊戲不會揮出去，要重新按。
- 體力用完會先停手，等體力回到大約三成（至少夠打 3 下）再繼續；一滴一滴擠出來打反而比較慢。

### 武器 Combo（特殊攻擊）

WeaponData 的 **Combo** 欄位：連續攻擊 **Finisher After** 下之後，**下一次**攻擊變成特殊攻擊。
玩家頭上的小方塊（`ComboPips`）顯示累積幾下，集滿時方塊和武器會閃金光。
**Finisher Keep Time** 秒沒攻擊、或換武器，就重新算。

| 武器 | 打幾下後 | Finisher | 效果 |
|---|---|---|---|
| 劍 | 3 | SwordWave | 半月形劍氣往前飛約 9 格，貫穿敵人，碰到牆或石頭消失（傷害 ×1.2） |
| 斧頭 | 2 | GroundSlam | 以玩家為中心 3 格的衝擊波，震退敵人（×1.5） |
| 匕首 | 5 | KnifeFan | 扇形丟 5 把飛刀（每把 ×1） |
| 蓄力刀 | 2 | SpinSlash | 轉一整圈，背後也打得到（×1.3，再乘蓄力倍率） |
| 弓 | 3 | PowerArrow | 大箭、貫穿所有敵人（×2） |
| 弩 | 4 | ScatterShot | 扇形射 5 支箭（每支 ×0.8） |
| 法杖 | 2 | ChainCircles | 中間 1 個大法陣，周圍再接連炸 4 個（周圍 ×0.7） |

想做新的特殊攻擊：在 `WeaponFinisher` 加一個名字，再到 `SwordController` 的 `FireMeleeFinisher()`（揮砍類）或射擊、施放那幾段加上效果。

### 終極進化和大招（R 鍵，組員 E）

商店最右邊的卡片花 **1000 G** 讓**手上這把武器**終極進化，之後拿著它按 **R** 放大招。
每一種武器要分開買；同一局裡換武器再換回來還是進化過的；重新開始一局就沒有了。

| 武器 | 大招 | 效果 | 傷害 | 冷卻 |
|---|---|---|---|---|
| 劍 | Blades of Ra | 光劍雨砸在附近每隻敵人身上，最後一把巨劍落地 | 560 | 30 秒 |
| 斧頭 | Tomb Breaker | 跳起來砸地，大範圍地裂 | 600 | 28 秒 |
| 匕首 | Anubis Execution | **單體**：瞬移連斬一隻敵人，最後一擊處決。附近沒有敵人不能放（不會浪費冷卻） | 1200 | 24 秒 |
| 蓄力刀 | Wings of Horus | 張開翅膀，舉起巨大的光劍往前劈下（前方一長條） | 1100 | 26 秒 |
| 弓 | Rain of Neith | 滑鼠位置下大範圍箭雨，最後一支巨箭 | 600 | 30 秒 |
| 弩 | Wadjet's Fang | **單體高輸出**：持續光束，跟著滑鼠慢慢轉，貫穿一直線 | 1200 | 26 秒 |
| 法杖 | Falling Sun | 滑鼠位置掉下一顆太陽，地上繼續燃燒 | 700 | 34 秒 |

- 傷害會再乘上攻擊力被動，也會爆擊。放大招時玩家不會受傷。**時間不會變慢、鏡頭不會拉遠**。
- 大部分的大招放的時候可以繼續走；只有斧頭（跳起來）、匕首（瞬移）、蓄力刀（舉劍）那 2～3 秒不能走。
- 大招可以打穿盾兵的盾牌。
- 哪一招、傷害、冷卻在 WeaponData 的 **Ultimate** 欄位；名字、說明、顏色和價格在 `WeaponEvolution`。
- 用大招打死最後一隻敵人時，會等大招放完才開商店。
- 程式在 `Assets/Scripts/Ultimates`：`UltimateController`（按鍵、冷卻）、`UltimateMoves`（7 招的動作）、
  `UltHit`（算傷害）、`UltScreen`（變暗、閃光）、`WeaponEvolution`（哪些武器進化了）。
- 圖片在 `Assets/Resources/Ult`、音效是 `Assets/Resources/Audio` 裡 `ult_` 開頭的檔案，用一樣的檔名蓋掉就能換。
- 別的程式想知道大招放完沒：`UltimateController.IsBusy`。

---

## 組員 C（敵人）

### 八種敵人

`EnemyController`（C 的）負責血量、受傷、掉金幣、繞路；**怎麼攻擊**寫在 `Assets/Scripts/Enemies` 裡的小程式，
每種敵人的 Prefab 上掛一個（都繼承 `EnemyBehaviour`）。沒有掛的話，就用 `EnemyController` 原本的打法。

| Prefab | 第幾間開始 | 怎麼打玩家 | 怎麼對付 | 血量 | 金幣 |
|---|---|---|---|---|---|
| `Enemy(Melee)` 木乃伊 | 1 | 4 格外就撲過來（紅線是撲的方向），落地再補一爪 | 往旁邊閃 | 130 | 12 |
| `Enemy(Contact)` 聖甲蟲 | 1 | S 形靠近，抖一下之後高速衝撞；撞完會暈一下 | 閃開後趁牠暈打 | 90 | 12 |
| `Enemy(Range)` 弓箭手 | 1 | **邊繞圈邊射**，保持 7 格左右，最遠 11 格就開火；越後面一次射越多發（最多 3 發） | 躲石頭後面、貼上去打 | 85 | 14 |
| `Enemy(Bomber)` 自爆蟲 | 2 | 衝過來，閃爍 0.65 秒後爆炸 | 打退牠會中斷爆炸；**直接打死的話，改成炸旁邊的敵人**，不會炸到玩家 | 45 | 10（自爆不給） |
| `Enemy(Guard)` 盾兵 | 3 | 舉盾慢慢靠近，正面打不動 | 繞到背後、打破盾牌、趁牠攻擊時打，或用大招 | 130＋盾 | 18 |
| `Enemy(Brute)` 巨大石像 | 4 | 砸地；太遠就跳過來。死掉分裂成 3 隻小的 | 看到紅圈就離開 | 420 | 40 |
| `Enemy(Assassin)` 貓刺客 | 6 | 消失後出現在旁邊，沿著紅線斬過來 | 離開紅線 | 95 | 20 |
| `Enemy(Shaman)` 鷺頭祭司 | 7 | 幫 9 格內的同伴補血；在地上放詛咒圈 | **優先打掉**，打到牠會中斷補血 | 110 | 24 |

- 每種新敵人第一次出現的那間，第 1 波一定會有一隻。出現機率和一波最多幾隻在 `WaveManager.prefab` 的 **Unlocks**。
- **前幾間比較溫和**（`EnemyBehaviour.Skill`，第 1 間 0.2，每間 +0.16，第 6 間起是 1）：預警比較久、出手間隔比較長、不太會預判玩家往哪裡走。
- **輪流攻擊**（`TakeTurn()`）：同一時間最多 2 隻近戰加 2 隻遠程一起出手，每 2 間多 1 隻，其他的在旁邊繞。不然一大群同時撲過來會躲不掉。
- 被打到一次的敵人，不管多遠都會追過來。一直被打的小怪最多站不穩 0.75 秒，之後 1.1 秒內不會再站不穩（不會被連打到不能動）。
- 用 Prefab 上的 **Attack Cooldown、Windup Time、Detection Range** 調整，或調小程式自己的欄位（例如 `EnemyLunger` 的 Lunge Distance）。

**做一種新敵人：**

1. 寫一個繼承 `EnemyBehaviour` 的程式，在 `Tick(distance)` 裡寫行為。走路用 `enemy.WalkTo(...)`，射子彈用 `enemy.Shoot(...)`，
   範圍攻擊用 `EnemyBlast.Spawn(...)`，畫紅線用 `ShowLine(...)`。`EnemyLunger` 最短，可以照著改。
2. 複製一個敵人的 Prefab，把上面的小程式換成新的，換圖片、改血量和金幣。
3. 拖進 `WaveManager.prefab` 的 **Unlocks**，填第幾間開始出現。

- **傷害一律用「格」**：`Contact Damage`、`EnemyContactDamage` 的 Damage、子彈傷害都是 **1**（玩家只有 3 格血）。
- 死掉掉 **Gold Drop** 枚金幣（自動套用掠奪加成），同一幀被打兩次也只會死一次。
- 在水裡移動速度 × 0.5。
- **會繞過石頭**（組員 E 的 `EnemyPath`）：中間沒東西就直直走，被石頭或牆擋住就找最短的路繞過去。遠程敵人被石頭擋住射不到時，會繞到看得到玩家的地方才射。Boss 也會繞（衝撞除外）。
  自己寫會追玩家的東西：每次移動前問 `EnemyPath.Next(自己的位置, 玩家的位置, 身體一半寬)`，往它回答的點走就好。
- Layer：玩家在 `Player`、敵人在 `Enemy`，兩者設定成**互相穿過**；衝撞判定框和子彈在 `EnemyAttack`。
- 程式類別名稱是 `EnemyController`（大寫 C）。槍的子彈程式是 `ProjectileController`（檔名和類別名稱要一樣，Unity 才找得到）。

### Boss

每到 Boss 房間（第 5、10、15… 間），小怪打完後 GameManager 複製一隻 Boss 出來，並套用那間的難度。
每次隨機挑一隻，全部出現過一輪才會重複。畫面上方有大血條（`BossBarUI`），打倒掉 400 金幣（再乘那間的倍率）。

| Boss | 基本血量 | 第 5 間的血量 | 招式（每次隨機，不會一直重複） |
|---|---|---|---|
| `Boss`（陵墓守衛，SampleScene 裡，一直藏著的範本） | 3600 | 10196 | 三連斬、跳砍、劍雨、十字光束、震波（階段 2） |
| `Boss_ApisBull`（公牛） | 3500 | 9913 | 衝撞（**撞到牆會暈 1.2 秒**）、踩踏、地裂、落石、震波 |
| `Boss_AnubisHunter`（獵人） | 3000 | 8497 | 連射、環射、箭雨、追魂箭、審判光束、十字光陣與旋轉彈幕（階段 2） |
| `Boss_SoulPriest`（祭司） | 3000 | 8497 | 召喚小怪（最多 5 隻）、詛咒、靈彈、怨靈、墓環、邪眼光束（階段 2）、玩家靠近就瞬移 |

**三個階段**：血量剩 66%、33% 時換階段，走得更快、休息更短、每招更多下。
**紅色**區域是馬上會受傷的地方，震波的**綠色**缺口是安全的。

後面 3 隻在 `Assets/GameObject/Bosses`，放在 GameManager 的 **Extra Bosses**。
做新的 Boss：寫一個繼承 `BossBase` 的程式，在 `Act()` 裡寫「一輪攻擊」（紅圈、光束、扇形、震波可以直接用 `EnemyHazard`），
再複製其中一個 Prefab、換成新的程式、拖進 Extra Bosses。這種 Boss 會把 `EnemyController` 的 **External Control** 打開，
C 的移動和攻擊就不會執行，但血量、受傷、掉金幣還是用 C 的。

### 小怪掉武器（`WeaponDropper`，組員 E）

SampleScene 的 `WeaponDropper`：小怪死掉時 **8%** 機率在原地掉一把武器，走過去按 **F** 撿（戰鬥組的 `PlayerWeaponPickup`）。
不會掉手上正在用的那把；Boss 不掉；換房間時沒撿的會清掉。Inspector 可以調 **Drop Chance** 和 **Drop Pool**（7 把都在裡面）。

自己做新的地形也可以讓人變慢：Collider2D 勾 **Is Trigger**，再加上 `SlowZone` 元件，
移動程式把速度乘上 `SlowZone.MultiplierFor(rb)`。

---

## 組員 D（關卡流程）

**已經在 `integration` branch 接好了**，D 之後請從 integration 繼續改（先把 integration merge 進 D）。

流程（**無限關卡**，預設）：進場景 → 第 1 間房間 → 一波一波生敵人 → 全部打完 → 商店 → 按 Continue → 下一間 → …一直打下去，**直到玩家死掉**。
每 5 間（第 5、10、15… 間）小怪打完會出 **Boss**，打倒 Boss 才進商店。失敗畫面會顯示這次到第幾間和最高紀錄（`RunRecord.BestRoom`）。
GameManager 的 **Endless** 關掉就變回一般模式：打完 Rooms To Win 間（最後一間有 Boss）就勝利。

**難度曲線**（GameManager 的「難度曲線」欄位，第 1 間全部 1 倍）：

| 每多一間房間 | 預設 | 第 5 間 | 第 10 間 | 第 20 間 |
|---|---|---|---|---|
| 敵人血量 | +20%，再乘 1.12（越後面加越快） | ×2.8 | ×7.8 | ×41.3 |
| 移動速度 | +3%（最多 1.5 倍） | ×1.12 | ×1.27 | ×1.5 |
| 攻擊速度 | +3%（最多 1.6 倍） | ×1.12 | ×1.27 | ×1.57 |
| 每波數量 | +13%（不超過 40 隻） | ×1.52 | ×2.17 | ×3.47 |
| 波數 | 一開始 2 波，每 5 間 +1 波（最多 4 波） | 2 波 | 3 波 | 4 波 |
| 敵人傷害 | 每 6 間 +1 格 | 1 格 | 2 格 | 4 格 |
| 掉的金幣 | +10%（商店每間也貴 25%） | ×1.4 | ×1.9 | ×2.9 |

**要調難度，改 `Assets/GameObjects/GameManager.prefab` 的 Inspector**，不要改程式裡的預設值：
Prefab 已經存了自己的數字，改程式的預設值不會有效果（其他 Prefab 也一樣）。

難度由 GameManager 算成 `RoomDifficulty`，交給 `WaveManager.StartWaves(difficulty)`，生敵人時用 `difficulty.ApplyTo(enemy)` 套上去。

| 程式 | 做什麼 | Inspector 可以調的 |
|---|---|---|
| `GameManager` | 整局流程：開局、開商店、換房間、Boss 房間放出 Boss、難度曲線。Boss 出現在離玩家至少 5 格的地板上；畫面上方顯示「Room 7    Wave 2 / 4」或「BOSS」 | **Endless**、Rooms To Win（一般模式幾間算贏）、Price Increase Per Room、**Boss**（範本）、Boss Spawn Distance、**Boss Every Rooms**（5）、難度曲線各數值 |
| `WaveManager` | 一波清完才生下一波；敵人放在它底下，用「還剩幾隻」判斷打完沒。每波數量跟地圖大小成正比：地板格數 ÷ 100（四捨五入），最少 5 隻（最大的地圖約 22 隻），再乘難度，最多 40 隻；從 Enemy Prefabs 和已經解鎖的 Unlocks 裡隨機挑 | Enemy Prefabs、Waves、Time Between Waves、Tiles Per Enemy（100）、Min / Max Enemies Per Wave（5 / 40）、Safe Radius（5）、**Unlocks**（後面才出現的敵人） |
| `RoomManager` | 生成地圖；換房間時會先清掉舊地圖；把哪幾格是牆或石頭告訴 `EnemyPath`（敵人繞路用）。石頭和水怎麼擺由 `RoomLayout` 決定（見下面「地形」）。加新的障礙物時，要在 `GenerateMap()` 的 `blocked` 那一行也算進去 | 地板、牆、石頭、水的 prefab、**Merge Floor**（地板合併成一塊，比較不卡；圖片會用重複拼貼的方式鋪滿，可以用有花紋的圖） |
| `water.prefab` | 水可以走過去，但在裡面速度 × 0.5（`SlowZone`） | SlowZone 的 Speed Multiplier |
| `EnemyCountManager` | 只記數量，**不再暫停遊戲** | |

**地形**（`RoomLayout`，換房間時隨機挑一種，顏色也有 5 種）：

| 種類 | 長什麼樣子 |
|---|---|
| Scattered | 原本的：石頭和水隨機散落 |
| Pillars | 一排一排的柱子，像神殿 |
| Chambers | 用牆隔成幾個小房間，中間有門 |
| River | 一條河穿過中間（走進去會變慢） |
| Courtyard | 中庭，外圍有一圈牆 |
| Oasis | 好幾個圓形水池，旁邊有石頭 |
| Arena | Boss 房間專用：空曠，只有幾根柱子可以躲 |

不管哪一種，玩家出生的中間一定是空的，而且**每一塊地板都走得到**（`ConnectEverything` 會把被圍起來的地方打通）。
做新的地形：在 `Kind` 加一個名字，再到 `Build()` 加一段擺石頭和水的程式，走不走得到不用自己處理。

**讓遊戲順的幾個原則**（不然會看起來像幀數很低）：

- 會動的物件，Rigidbody2D 的 **Interpolate** 要設成 **Interpolate**（玩家、敵人、子彈都設好了）。物理每秒只更新 50 次，不開的話鏡頭跟著玩家會一頓一頓的。
- 一次生很多東西的話，分好幾幀生（WaveManager 每幀最多生 3 隻敵人）。
- 不要每一幀 `Debug.Log`、`Instantiate`、`GameObject.Find`。
- **在 Unity 編輯器裡**用電競滑鼠（每秒回報幾千次）快速轉，會一卡就是 0.1 秒，輸出的遊戲不會。`FastMouseFix` 在按 Play 時把多的滑鼠移動丟掉，所以不會卡了（只有 Windows 的編輯器會用到）。想關掉：上方選單 **Tools → 組員E → 快速滑鼠修正**。

**美術圖**：角色、怪物、地板、牆、水的圖都在 `Assets/picture/pixel`（程式畫的像素圖），用一樣的檔名蓋掉就會換圖。
會走路的角色有 3 張（`_0` 站著、`_1` `_2` 走路），由 `SpriteWalk` 輪流播放。

想在畫面上顯示「Room 1 / 3」「Wave 2 / 3」可以監聽：

```csharp
gameManager.OnRoomStarted += (room, total) => { /* 更新文字 */ };
waveManager.OnWaveStarted += (wave, total) => { /* 更新文字 */ };
```

---

## 所有人都可以用的小工具

| 想做什麼 | 怎麼寫 |
|---|---|
| 播音效 | `Sfx.Play("hit");`（檔案在 `Assets/Resources/Audio`，想換音效就用一樣的檔名蓋掉） |
| 震動鏡頭 | `GameFeel.Shake(強度, 秒數);` |
| 打中停頓一下 | `GameFeel.HitStop(0.05f);`（大招不要用，會一頓一頓的） |
| 在某個位置跳一行字 | `FloatingText.Spawn(位置, "text", 顏色);`（只能用英文，目前的字型沒有中文） |
| 看幀數 | 遊戲中按 **F3** |

音效、暫停選單（Esc）、操作提示、箭頭這些**不用放進場景**，進遊戲時 `GameBootstrap` 會自動建立。

---

## 場景裡需要放的東西

| 物件 | 元件 | 說明 |
|---|---|---|
| RunSystems | `CurrencyManager`、`PlayerStats`、`PassiveManager` | 換場景會保留，整局只要一個 |
| ShopManager | `ShopManager` | Item Pool 拖入 `Assets/Data/Passives` 裡的被動能力 |
| Canvas | `PlayerHealthDisplay`、`HealthUI`、`CoinUI`、`StatsPanelUI`、`ShopUI`、`GameResultUI` | 可以直接從 `E_ShopTest` 場景複製 |

> `E_ShopTest` 裡的玩家是假的（`FakePlayerController`，欄位跟 A 的一樣）。
> 換成真的玩家時：刪掉假玩家，把 HUD 上 `PlayerHealthDisplay` 的 **Component Name** 改回 `PlayerController`，
> **Player** 欄位留空（會自動找 Tag 是 Player 的物件）或拖入真的玩家。

想看全部接好的樣子：打開 `Assets/Scenes/E_ShopTest.unity` 按 Play。
需要重建這個場景：上方選單 **Tools → 組員E → 建立商店測試場景**。

## 商店價格

- 每間貴 25%（GameManager 的 Price Increase Per Room），**刷新的錢也會跟著變貴**。
- 同一個被動買越多次越貴：身上每有一個，下一個再貴 15%（ShopManager 的 **Repeat Price Increase**，設 0 就關掉）。補血藥這種消耗品不會。
  因為敵人掉的金幣變多了，沒有這條的話，把同一個攻擊力被動一直疊上去，第 10 間的攻擊力可以到 30 倍以上。
- 程式要拿價格用 `ShopManager.Instance.PriceOf(item)`，不要自己用 `item.price` 算。

測試時按 **G** 一次加 **1000 G**（`CurrencyTester`，不受掠奪加成影響）。正式版要把這個物件關掉。

## 新增被動能力

Project 視窗右鍵 → **Create → 組員E → 被動能力**，填好名稱、價格、稀有度、效果，
再拖進 ShopManager 的 Item Pool 就會出現在商店
（或打開有 ShopManager 的場景，按 **Tools → 組員E → 把所有被動能力與道具加入商店**）。

**消耗品**（例如補血藥）：勾選 **Consumable**，填 **Heal Amount**。
買了立刻生效，不會留在擁有清單，也不會套用 Modifiers；每次開商店都可能再出現。

效果計算：`最終值 = (基礎值 + Flat 加總) × (1 + Percent 加總)`

| 能力 | 基礎值 | 例子 |
|---|---|---|
| MaxHealth | 3 | Flat +1 → 4 顆心 |
| Attack | 1（= 100% 傷害） | Percent 0.2 → 120% |
| MoveSpeed | 5 | Percent 0.15 → 5.75 |
| CritChance | 0.05（= 5%） | Flat 0.05 → 10% |
| Luck | 0 | Flat 1 → 商店更容易出 Rare / Epic |
| Loot | 1（= 100% 金幣） | Flat 0.25 → 金幣多 25% |
| MaxMana / MaxStamina | 100 | Flat 25 → 上限 125 |
| ManaRegen / StaminaRegen | 8 / 40（每秒） | Percent 0.3 → 回復快 30% |
| AttackSpeed | 1（= 100%） | Percent 0.15 → 攻擊快 15% |
| ChargeSpeed | 1（= 100%） | Percent 0.25 → 蓄力快 25% |
| ComboCut | 0 | Flat 1 → 特殊攻擊少打一下（最少還是要 1 下） |
