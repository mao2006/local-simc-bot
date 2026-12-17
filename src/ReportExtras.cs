using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace SimCBot
{
    internal static class ReportExtras
    {
        // A specialization name may also denote a resource or damage school.
        // Resolve talent headings separately from ordinary spell labels.
        static readonly Dictionary<string,string> TreeTitles = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
            {"Affliction","痛苦"},{"Annihilator","湮灭者"},{"Arcane","奥术"},{"Arms","武器"},{"Assassination","刺杀"},
            {"Balance","平衡"},{"BeastMastery","野兽控制"},{"Beast Mastery","野兽控制"},{"Blood","鲜血"},
            {"Brewmaster","酒仙"},{"Colossus","巨神兵"},{"Deathbringer","死亡使者"},{"Deathstalker","死亡猎手"},
            {"Demonology","恶魔学识"},{"Destruction","毁灭"},{"Devastation","湮灭"},{"Devourer","噬灭"},{"Diabolist","恶魔使者"},
            {"Druid of the Claw","利爪德鲁伊"},{"Elemental","元素"},{"Elune's Chosen","艾露恩的选民"},
            {"Enhancement","增强"},{"Farseer","先知"},{"Fel-Scarred","邪痕枭雄"},{"Feral","野性"},{"Fire","火焰"},
            {"Frost","冰霜"},{"Fury","狂怒"},{"Guardian","守护"},{"Havoc","浩劫"},{"Hellcaller","地狱召唤者"},
            {"Herald of the Sun","烈日先驱"},{"Lightsmith","圣光护卫"},{"Marksmanship","射击"},{"Master of Harmony","祥和宗师"},
            {"Outlaw","狂徒"},{"Pack Leader","兽群领袖"},{"Protection","防护"},{"Retribution","惩戒"},
            {"Rider of the Apocalypse","天启骑士"},{"San'layn","萨莱因"},{"Scalecommander","鳞长"},{"Sentinel","哨兵"},
            {"Shadow","暗影"},{"Slayer","屠戮者"},{"Spellslinger","法术洪流"},{"Stormbringer","风暴使者"},
            {"Subtlety","敏锐"},{"Sunfury","日怒"},{"Survival","生存"},{"Trickster","欺诈者"},{"Unholy","邪恶"},
            {"Vengeance","复仇"},{"Void-Scarred","虚空之痕"},{"Voidweaver","虚空编织者"},{"Wildstalker","荒野追猎者"},
            {"Discipline","戒律"},{"Restoration","恢复"},{"Holy","神圣"},{"Augmentation","增辉"},{"Preservation","恩护"}
        };
        // The native tables contain selected nodes, including free talents.
        // Read their point totals verbatim, not as the sum of the displayed ranks.
        static readonly Dictionary<string,string> Names = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
            {"enchant_helm__rune_of_avoidance","闪避符文"},{"enchant_shoulders__amirdrassils_grace","阿梅达希尔之赐"},
            {"enchant_helm__empowered_blessing_of_speed","强化加速祝福"},
            {"enchant_shoulders__silvermoons_mending","银月城治愈"},{"enchant_chest__mark_of_the_worldsoul","世界之魂印记"},
            {"forest_hunters_armor_kit","森林猎手的护甲片"},{"enchant_boots__lynxs_dexterity","山猫之敏"},
            {"enchant_ring__eyes_of_the_eagle","鹰眼神视"},{"enchant_weapon__rite_of_the_hashey","哈谢仪式"},
            {"thalassian_phoenix_oil","萨拉斯凤凰之油"}
        };
        static readonly Dictionary<string,string> Slots = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
            {"Head","头部"},{"Neck","颈部"},{"Shoulders","肩部"},{"Chest","胸部"},{"Back","背部"},
            {"Wrists","手腕"},{"Hands","手部"},{"Waist","腰部"},{"Legs","腿部"},{"Feet","脚部"},
            {"Finger1","戒指一"},{"Finger2","戒指二"},{"Trinket1","饰品一"},{"Trinket2","饰品二"},
            {"Main Hand","主手"},{"Off Hand","副手"},{"Ranged","远程"}
        };
        static readonly Dictionary<string,string> Stats = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
            {"Crit","暴击"},{"Haste","急速"},{"Mastery","精通"},{"Vers","全能"},{"Leech","吸血"},
            {"Avoidance","闪避"},{"RunSpeed","移动速度"},{"Speed","速度"},{"Sta","耐力"},{"Agi","敏捷"},
            {"Int","智力"},{"Str","力量"},{"Armor","护甲"},{"StrAgiInt","主属性"},{"StrAgi","力量或敏捷"},
            {"AgiInt","敏捷或智力"},{"StrInt","力量或智力"},{"AP","攻击强度"},{"SP","法术强度"},
            {"Dodge","躲闪"},{"Parry","招架"},{"Block","格挡"}
        };
        static string Plain(string text) {
            return WebUtility.HtmlDecode(Regex.Replace(text, @"<[^>]*>", "")).Trim();
        }
        static string Name(Func<string,string> translate, string key, string fallback) {
            var value = translate == null ? null : translate(key);
            if (string.IsNullOrWhiteSpace(value) || Regex.IsMatch(value, "[a-zA-Z]")) {
                if (!Names.TryGetValue(key, out value)) value = fallback;
            }
            return WebUtility.HtmlEncode(value);
        }
        static string Section(string html, string start, string end) {
            int a = html.IndexOf(start, StringComparison.OrdinalIgnoreCase);
            if (a < 0) return "";
            int b = html.IndexOf(end, a + start.Length, StringComparison.OrdinalIgnoreCase);
            return html.Substring(a, (b < 0 ? html.Length : b) - a);
        }
        static void Talents(StringBuilder html, string player, Func<string,string> translate) {
            var trees = Section(player, "<div class=\"player-section talents\">", "<div class=\"player-section");
            int index=0, seq=0;
            foreach (Match table in Regex.Matches(trees, @"(?s)<table class=""sc talents"">(.+?)</table>")) {
                var heading = Regex.Match(table.Value, @"<th colspan=""\d+"">([^<]+) Talents \[(\d+)\]</th>");
                if (!heading.Success) continue;
                string tree = index == 0 ? "职业" : index == 1 ? "专精" : "英雄";
                var rows = new StringBuilder();
                // Native hero-tree rows with a single node can omit </tr>.
                foreach (Match row in Regex.Matches(table.Value, @"(?s)<tr><th class=""right"">(\d+)</th>(.*?)(?=<tr>|</tr>|</table>)")) {
                    var tags = new StringBuilder();
                    foreach (Match node in Regex.Matches(row.Groups[2].Value, @"(?s)<td\b[^>]*>(.*?)</td>")) {
                        var pick = Regex.Match(Plain(node.Groups[1].Value), @"^(.+?)\s*\[(\d+)\]\s*(\*)?$");
                        if (!pick.Success || pick.Groups[2].Value=="0") continue;
                        var name = Name(translate, pick.Groups[1].Value.Trim(), "天赋 " + (++seq));
                        tags.Append("<span>").Append(name).Append(" · ").Append(pick.Groups[2].Value).Append(" 级");
                        if (pick.Groups[3].Success) tags.Append("（未点满）");
                        tags.Append("</span>");
                    }
                    if (tags.Length > 0) rows.Append("<tr><td>第 ").Append(row.Groups[1].Value)
                        .Append(" 层</td><td><div class=\"tags\">").Append(tags).Append("</div></td></tr>");
                }
                if (rows.Length == 0) continue;
                if (index++ == 0) html.Append("<h3>已选天赋</h3><p>投入点数不含系统赠送的天赋。下表列出所有已选节点及当前等级。</p>");
                string title;
                var headingName = Plain(heading.Groups[1].Value);
                title=ChineseReport.Lookup("tree_"+headingName);
                if (title==""&&!TreeTitles.TryGetValue(headingName, out title)) title = Name(ChineseReport.Lookup, headingName, tree + "天赋");
                html.Append("<div class=\"scroll\"><table><thead><tr><th>").Append(tree)
                    .Append("</th><th>").Append(title).Append(" · 投入 ").Append(heading.Groups[2].Value)
                    .Append(" 点</th></tr></thead><tbody>").Append(rows).Append("</tbody></table></div>");
            }
        }
        static void SetBonuses(StringBuilder html, string player, Func<string,string> translate) {
            var set = Section(player, "<th>Set Bonus</th>", "</table>");
            bool first = true;
            foreach (Match list in Regex.Matches(set, @"(?s)<ul\b[^>]*>(.*?)</ul>")) {
                var entries = Regex.Matches(list.Value, @"(?s)<li\b[^>]*>(.*?)</li>");
                if (entries.Count < 2) continue;
                var title = Regex.Match(Plain(entries[0].Groups[1].Value), @"^(.+?)\s*\(([^)]+)\)$");
                var id = Regex.Match(entries[0].Value, @"item-set=(\d+)");
                string fallback = id.Success ? "套装 " + id.Groups[1].Value : "已激活套装";
                string label = Name(translate, title.Success ? title.Groups[1].Value.Trim() : Plain(entries[0].Value), fallback);
                var season = Regex.Match(title.Groups[2].Value, @"^MID(\d+)$", RegexOptions.IgnoreCase);
                if (season.Success) label += " · 第 " + season.Groups[1].Value + " 赛季";
                var tags = new StringBuilder();
                foreach (Match entry in entries) {
                    var bonus = Regex.Match(Plain(entry.Value), @"\((\d+)pc\)$");
                    if (!bonus.Success) continue;
                    tags.Append("<span>").Append(bonus.Groups[1].Value).Append(" 件套已激活</span>");
                }
                if (tags.Length == 0) continue;
                if (first) { html.Append("<h3>套装效果</h3>"); first = false; }
                html.Append("<div class=\"tags\"><span>").Append(label).Append("</span>").Append(tags).Append("</div>");
            }
        }
        static string Attributes(string text) {
            var list = new List<string>();
            foreach (Match part in Regex.Matches(text, @"([+-]?\d+(?:\.\d+)?)\s+([A-Za-z]+)\b")) {
                string key;
                if (Stats.TryGetValue(part.Groups[2].Value, out key)) list.Add(key + " " + part.Groups[1].Value);
            }
            return string.Join("、", list);
        }
        static string Enhancement(string text, Func<string,string> translate, bool temporary) {
            if (string.IsNullOrEmpty(text)) return "—";
            string stats = Attributes(text);
            var code = Regex.Match(text, @"\(([^()]+)\)");
            string key = code.Success ? code.Groups[1].Value : stats.Length > 0 ? "" : text.Trim(' ', '{', '}');
            if (key.Length == 0) return stats;
            string fallback = temporary ? "临时附魔" : "附魔";
            string value = Name(translate, key, "");
            if (value.Length == 0) {
                var ranked = Regex.Match(key, @"^(.+)_(\d+)$");
                value = ranked.Success ? Name(translate, ranked.Groups[1].Value, fallback) + "（品质 " + ranked.Groups[2].Value + "）" : fallback;
            }
            return stats.Length == 0 ? value : value + " · " + stats;
        }
        internal sealed class WornItem {
            public string Key, Token, Id, Level;
            public bool ActiveUse;
        }
        // The engine omits items without static stats from JSON. Require both the
        // native equipped row and its corresponding encoded profile before filling a gap.
        internal static IEnumerable<WornItem> Worn(string nativeHtml) {
            if(string.IsNullOrEmpty(nativeHtml))yield break;
            var gear=Section(nativeHtml,"<div class=\"player-section gear\">","</table>");
            var profile=Section(nativeHtml,"<div class=\"player-section profile\">","</p>");
            if(gear==""||profile=="")yield break;
            var parts=Regex.Matches(gear,@"(?s)<th class=""left"">([^<>]*)</th>\s*<td class=""left"">([^\r\n]*?)</td>\s*</tr>\s*<tr>\s*<th[^>]*></th>\s*<td class=""left small"">(.*?)</td>");
            foreach(Match row in parts){
                string slot=Plain(row.Groups[1].Value),token=Plain(row.Groups[2].Value);
                if(!Slots.ContainsKey(slot)||token=="")continue;
                string key=slot.ToLowerInvariant().Replace(' ','_');
                var match=Regex.Match(profile,@"<br\s*/?>"+Regex.Escape(key+"="+token)+@",id=(\d+)\b");
                var details=Plain(row.Groups[3].Value);
                var level=Regex.Match(details,@"\bilevel:\s*(\d+)");
                if(!match.Success||!level.Success)continue;
                yield return new WornItem{Key=key,Token=token,Id=match.Groups[1].Value,Level=level.Groups[1].Value,
                    ActiveUse=Regex.IsMatch(details,@"item effects:\s*\{[^}]*\buse:")};
            }
        }
        static void Enhancements(StringBuilder html, string player, Func<string,string> translate) {
            var gear = Section(player, "<div class=\"player-section gear\">", "</table>");
            var rows = new StringBuilder();
            var parts = Regex.Matches(gear, @"(?s)<th class=""left"">([^<>]*)</th>\s*<td class=""left"">.*?</tr>\s*<tr>\s*<th[^>]*></th>\s*<td class=""left small"">(.*?)</td>");
            foreach (Match item in parts) {
                var text = Plain(Regex.Split(item.Groups[2].Value, @"<br\s*/?>")[0]);
                var gems = Attributes(Regex.Match(text, @"\bgems:\s*\{([^}]+)\}").Groups[1].Value);
                var perm = Regex.Match(text, @"\benchant:\s*(\{[^}]*\}|[^,]+)").Groups[1].Value;
                var temp = Regex.Match(text, @"\btemporary_enchant:\s*([^,]+)").Groups[1].Value;
                if (gems.Length == 0 && perm.Length == 0 && temp.Length == 0) continue;
                string slot;
                if (!Slots.TryGetValue(Plain(item.Groups[1].Value), out slot)) slot = "其他部位";
                rows.Append("<tr><td>").Append(slot).Append("</td><td>").Append(Enhancement(perm, translate, false))
                    .Append("</td><td>").Append(gems.Length == 0 ? "—" : gems).Append("</td><td>")
                    .Append(Enhancement(temp, translate, true)).Append("</td></tr>");
            }
            if (rows.Length > 0) html.Append("<h3>附魔与宝石</h3><div class=\"scroll\"><table><thead><tr><th>部位</th><th>附魔或护甲片</th><th>宝石与插槽加成</th><th>临时附魔</th></tr></thead><tbody>")
                .Append(rows).Append("</tbody></table></div>");
        }
        static void KnownIssues(StringBuilder html, string player, Func<string,string> translate) {
            var section = Section(player, ">Known Bugs and Issues</h3>", "</div>");
            var rows = new StringBuilder();
            foreach (Match issue in Regex.Matches(section, @"(?s)<h3>([^<]+)</h3>\s*<table\b.*?</table>")) {
                string detail;
                switch (Plain(issue.Groups[1].Value)) {
                    case "The ETL cache for both tigers resets to 0 when either spawn":
                        detail = "任意一只白虎出现时，两只白虎的伏虎强雷累计值都会清零。"; break;
                    case "Chi Burst consumes both stacks of the buff on use":
                        detail = "施放真气爆裂会同时消耗两层增益。"; break;
                    case "Press the Advantage Tiger Palm does not trigger Overwhelming Force":
                        detail = "顺水推舟触发的猛虎掌不会触发无匹之劲。"; break;
                    case "Zenith does not grant Zenith Stomp charges when reused before the Zenith buff cooldown elapses.":
                        detail = "在" + Name(translate, "zenith", "巅峰状态") + "增益的内部冷却结束前再次施放该技能，不会获得" +
                            Name(translate, "zenith_stomp", "巅峰践踏") + "的充能。"; break;
                    default:
                        detail = Name(translate, issue.Groups[1].Value, "");
                        if (detail.Length == 0) continue;
                        break;
                }
                var date = Regex.Match(issue.Value, @"\d{4}-\d{2}-\d{2}");
                var status = Regex.Match(issue.Value, @">(YES|NO)<");
                rows.Append("<tr><td>").Append(date.Success ? date.Value : "—").Append("</td><td>").Append(detail)
                    .Append("</td><td>").Append(status.Success ? status.Groups[1].Value == "YES" ? "一致" : "不一致" : "未注明")
                    .Append("</td></tr>");
            }
            if (rows.Length > 0) html.Append("<h3>职业已知问题</h3><p>这些记录适用于职业模块，不代表本次战斗中一定触发。</p><div class=\"scroll\"><table><thead><tr><th>记录日期</th><th>游戏内表现</th><th>模拟与游戏对照</th></tr></thead><tbody>")
                .Append(rows).Append("</tbody></table></div>");
        }
        public static string Render(string nativeHtml, Func<string,string> translate, Func<string,string> talentName) {
            if (string.IsNullOrEmpty(nativeHtml)) return "";
            var player = Section(nativeHtml, "<div id=\"player1\"", "<div id=\"player");
            if (player.Length == 0) player = nativeHtml;
            var html = new StringBuilder();
            SetBonuses(html, player, translate);
            Enhancements(html, player, translate);
            Talents(html, player, talentName);
            KnownIssues(html, player, translate);
            return html.ToString();
        }
    }
}
