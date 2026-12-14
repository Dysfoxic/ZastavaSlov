using System;
using UnityEngine;

namespace Zastava
{
    public sealed partial class PrototypeView
    {
        private static readonly string[] SkillBranches = { "Снабжение", "Вооружение", "Оборона" };

        private void OpenMetaMenu()
        {
            progress.Reload();
            menu = true;
            seedMenu = false;
            metaMenu = true;
            dictionaryTab = false;
            victoryScroll = Vector2.zero;
            battle = null;
        }

        private void DrawMetaMenu()
        {
            Overlay(R(190, 96, 1060, 708));
            Text(R(224, 120, 676, 57), "Метапрогрессия", 41, Paper, true);
            Text(R(872, 129, 342, 39), $"Очки навыков  {progress.Points}", 24, Amber, true, TextAnchor.MiddleRight);

            if (Button(R(226, 190, 216, 43), "Древо навыков", dictionaryTab ? PanelLight : Amber, dictionaryTab ? Paper : Ink))
                dictionaryTab = false;
            if (Button(R(452, 190, 255, 43), "Победный словарь", dictionaryTab ? Amber : PanelLight, dictionaryTab ? Ink : Paper))
                dictionaryTab = true;
            if (Button(R(1060, 190, 154, 43), "Назад", PanelLight, Paper))
                metaMenu = false;

            if (dictionaryTab)
                DrawVictoryDictionary();
            else
                DrawSkillTree();

            if (progress.Error != null)
                Text(R(226, 747, 980, 30), progress.Error, 16, Red, true);
        }

        private void DrawSkillTree()
        {
            Text(R(226, 246, 970, 32), "Навыки действуют с начала следующего забега.", 17, Muted);
            const float width = 314;
            const float height = 114;
            const float step = 132;
            int levels = MetaProgress.Skills.Length / SkillBranches.Length;
            for (int branch = 0; branch < SkillBranches.Length; branch++)
            {
                float x = 226 + branch * 337;
                Text(R(x, 289, width, 35), SkillBranches[branch], 23, Paper, true);
                for (int tier = 0; tier < levels; tier++)
                {
                    var skill = MetaProgress.Skills[branch * levels + tier];
                    float y = 333 + tier * step;
                    bool owned = progress.HasSkill(skill.Id);
                    bool unlocked = tier == 0 || progress.HasSkill(skill.Parent);
                    if (tier > 0)
                        Draw(R(x + width / 2 - 1, y - step + height, 2, step - height), unlocked ? Green : PanelLight);
                    Draw(R(x, y, width, height), Ink);
                    Border(R(x, y, width, height), owned ? Green : unlocked ? PanelLight : Panel);
                    Text(R(x + 13, y + 6, 289, 28), skill.Name, 19, owned ? Green : Paper, true);
                    Text(R(x + 13, y + 34, 289, 23), SkillDescription(skill), 15, Muted);
                    string action = owned ? "Открыт" : !unlocked ? $"{skill.Price} очк. · Нужен «{MetaProgress.Skills[branch * levels + tier - 1].Name}»"
                        : $"Открыть · {skill.Price} очк.";
                    var actionRect = R(x + 13, y + 65, 288, 33);
                    bool canBuy = unlocked && !owned && progress.CanBuy(skill);
                    if (owned)
                        Text(actionRect, action, 15, Green, true);
                    else if (Button(actionRect, action, canBuy ? Amber : PanelLight, canBuy ? Ink : Muted, canBuy, 15))
                        progress.TryBuy(skill);
                }
            }
        }

        private static string SkillDescription(MetaSkill skill)
        {
            string amount = skill.Amount.ToString("0.##", Russian);
            return skill.Bonus switch
            {
                MetaBonus.Wood => $"+{amount} дерева на старте",
                MetaBonus.Gold => $"+{amount} золота на старте",
                MetaBonus.Harvest => $"+{amount}% к скорости добычи",
                MetaBonus.Damage => $"+{amount}% к урону оружия",
                MetaBonus.AttackRate => $"+{amount}% к скорострельности",
                MetaBonus.Range => $"+{amount} кл. к дальности оружия",
                MetaBonus.Health => $"+{amount}% к максимальному ХП",
                MetaBonus.Armor => $"+{amount} брони всем постройкам",
                MetaBonus.Healing => $"+{amount}% к получаемому лечению",
                _ => "",
            };
        }

        private void DrawVictoryDictionary()
        {
            var entries = progress.Victories;
            Text(R(226, 246, 970, 32), $"Слов в словаре  {entries.Count}", 17, Muted, true);
            if (entries.Count == 0)
            {
                Paragraph(226, 303, 664, "Переживи все волны на уровне по слову. Первая победа добавит слово в словарь и принесёт очки по его стоимости.", Paper, 21);
                if (Button(R(226, 395, 270, 46), "Создать уровень", Amber, Ink))
                {
                    metaMenu = false;
                    seedMenu = true;
                }
                return;
            }
            const int columns = 3, pitch = 55;
            const float height = 438;
            int rows = (entries.Count + columns - 1) / columns;
            victoryScroll = GUI.BeginScrollView(R(226, 291, 988, height), victoryScroll, R(0, 0, 964, rows * pitch));
            int first = Math.Max(0, Mathf.FloorToInt(victoryScroll.y / pitch) - 1);
            int end = Math.Min(rows, first + Mathf.CeilToInt(height / pitch) + 2);
            for (int row = first; row < end; row++)
                for (int column = 0; column < columns; column++)
                {
                    int index = entries.Count - 1 - (row * columns + column);
                    if (index < 0)
                        break;
                    var item = entries[index];
                    var rect = R(column * 323, row * pitch, 307, 47);
                    Draw(rect, Ink);
                    Text(R(rect.x + 12, rect.y, 224, 47), item.word, item.word.Length > 16 ? 14 : 18, Paper, true);
                    Text(R(rect.x + 235, rect.y, 61, 47), $"+{item.points}", 17, Green, true, TextAnchor.MiddleRight);
                }
            GUI.EndScrollView();
        }
    }
}
