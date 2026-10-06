using UnityEngine;

namespace Mayday
{
    /// <summary>Recipe book and inventory UI, drawn in MaydayUI's 1920 × 1080 canvas.</summary>
    public sealed class MaydayCraftingUI
    {
        public int SelectedSystem { get; set; }
        public bool RepairTab { get; set; }
        // Top-left screen coordinates, matching Unity's IMGUI mouse positions.
        public Rect ActionButtonScreenRect
        {
            get
            {
                float scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
                return new Rect((Screen.width - 1920 * scale) / 2 + 1204 * scale,
                    (Screen.height - 1080 * scale) / 2 + 530 * scale, 480 * scale, 62 * scale);
            }
        }

        readonly Color backdrop = new(.014f, .027f, .029f, .78f);
        readonly Color panel = new(.055f, .105f, .115f, .99f);
        readonly Color inset = new(.027f, .067f, .075f);
        readonly Color border = new(.18f, .29f, .29f);
        readonly Color cream = new(.95f, .93f, .85f);
        readonly Color muted = new(.59f, .71f, .70f);
        readonly Color orange = new(1f, .56f, .29f);
        readonly Color green = new(.45f, .83f, .65f);
        readonly string[] kitNames = { "엔진 수리 키트", "연료 수리 키트", "전기 수리 키트", "항법 수리 키트", "동체 수리 키트" };
        readonly string[] systemCodes = { "ENG", "FUEL", "ELEC", "NAV", "HULL" };
        GUIStyle text, button;
        MaydaySession session;

        public void Draw(MaydaySession owner, Font font)
        {
            session = owner;
            SelectedSystem = Mathf.Clamp(SelectedSystem, 0, 4);
            Init(font);
            Fill(0, 0, 1920, 1080, backdrop);
            Fill(136, 66, 1648, 948, border);
            Fill(140, 70, 1640, 940, panel);
            Fill(140, 70, 1640, 5, orange);
            Label(180, 104, 350, 45, "제작대", 34, cream, true);
            Label(181, 151, 330, 27, "MAYDAY / FIELD WORKSHOP", 14, muted);

            if (Button(548, 107, 234, 58, "제작", !RepairTab)) RepairTab = false;
            if (Button(792, 107, 234, 58, "기체 정비", RepairTab)) RepairTab = true;
            if (Button(1530, 107, 210, 58, "TAB  닫기")) session.CloseCrafting();
            Fill(180, 196, 1560, 2, border);
            RecipeBook();
            if (RepairTab) RepairPanel(); else CraftPanel();
            Inventory();
            if (Time.unscaledTime < session.NoticeUntil)
            {
                Fill(532, 904, 1208, 43, inset);
                Label(550, 913, 1170, 32, session.Notice, 17, cream);
            }
            Label(180, 968, 1540, 28, "TAB / ESC 닫기     M 자유 비행 지도     ·     재료는 E로 수집합니다. 제작 중에도 세계는 계속 움직입니다.", 16, muted);
        }

        void Init(Font font)
        {
            if (text != null) return;
            text = new GUIStyle(GUI.skin.label) { font = font, richText = false, wordWrap = true, padding = new RectOffset() };
            button = new GUIStyle(GUI.skin.button)
            {
                font = font, fontSize = 21, alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(12, 12, 8, 8), border = new RectOffset(), richText = false
            };
            button.normal.background = button.hover.background = button.active.background = Texture2D.whiteTexture;
            button.normal.textColor = button.hover.textColor = button.active.textColor = cream;
        }

        void RecipeBook()
        {
            Label(180, 221, 320, 31, RepairTab ? "기체 시스템" : "제작법", 20, cream, true);
            for (int system = 0; system < 5; system++)
            {
                float y = 265 + system * 108;
                bool selected = system == SelectedSystem;
                string issue = session.CraftingIssue(system);
                float health = session.State.aircraft.health[system];
                if (Button(180, y, 300, 96, "", selected)) SelectedSystem = system;
                if (selected) Fill(180, y, 4, 96, orange);
                Icon(198, y + 19, 52, 3 + system);
                Label(267, y + 16, 204, 31, RepairTab ? MaydayRules.Systems[system] : kitNames[system], 19, cream, true);
                string detail = RepairTab ? session.IsCraftingRepair(system) ? "수리 중 " + Mathf.RoundToInt(session.RepairProgress(system) * 100) + "%" : system == 0 && session.State.aircraft.engineFault ? "엔진 고장 · 수리 필요" : system == 1 && session.State.aircraft.leak ? "연료 누출 · 수리 필요" : "내구도 " + health.ToString("0") + " / 100" : string.IsNullOrEmpty(issue) ? "제작 가능" : "재료 / 조건 확인";
                Color status = RepairTab ? (health < 40 ? orange : muted) : string.IsNullOrEmpty(issue) ? green : muted;
                Label(267, y + 53, 203, 26, detail, 15, status);
            }
            Label(184, 835, 290, 60, RepairTab ? "키트 1개로 내구도 +25\n비행 중 복구 상한 60" : "제작법을 선택하면 필요한\n재료가 제작 격자에 표시됩니다.", 16, muted);
        }

        void CraftPanel()
        {
            Label(550, 221, 500, 35, "3 × 3 제작 격자", 22, cream, true);
            Label(1100, 223, 615, 31, "제작법 미리보기 · 재료는 제작할 때 소모됩니다", 16, muted);
            Fill(532, 268, 1208, 402, inset);
            int[] slots = RecipeSlots(SelectedSystem);
            for (int slot = 0; slot < 9; slot++)
            {
                float x = 556 + slot % 3 * 108, y = 291 + slot / 3 * 108;
                int kind = slots[slot];
                bool enough = kind < 0 || session.CraftingAmount(kind) >= MaydayRules.Costs[SelectedSystem, kind];
                Slot(x, y, 96, kind, kind >= 0 ? "1" : "", !enough);
                if (kind >= 0) GUI.Label(new Rect(x, y, 96, 96), new GUIContent("", MaydayRules.Items[kind]), GUIStyle.none);
            }
            Label(909, 396, 105, 62, "→", 56, muted, true);
            Slot(1035, 354, 140, SelectedSystem + 3, "1", false);
            Label(1038, 510, 138, 30, "제작 결과", 16, muted, false, TextAnchor.MiddleCenter);
            Label(1204, 295, 488, 48, kitNames[SelectedSystem], 28, cream, true);
            Label(1204, 350, 478, 68, "해당 기체 부위에서 키트를 사용하면\n" + MaydayRules.Systems[SelectedSystem] + " 내구도를 25 회복합니다.", 21, muted);
            Label(1204, 437, 478, 34, "보유 키트   " + session.RepairKitCount(SelectedSystem), 20, green);
            string issue = session.CraftingIssue(SelectedSystem);
            if (Button(1204, 530, 480, 62, "키트 1개 제작", true, string.IsNullOrEmpty(issue)))
                session.Submit(new PlayerCommand { action = "craft", value = SelectedSystem });
            Label(1204, 611, 480, 42, string.IsNullOrEmpty(issue) ? "아래 가방의 키트를 선택한 뒤 수리를 시작하세요." : issue, 17, string.IsNullOrEmpty(issue) ? muted : orange);
            string tooltip = GUI.tooltip;
            if (!string.IsNullOrEmpty(tooltip)) Label(557, 629, 614, 28, tooltip, 16, cream);
        }

        static int[] RecipeSlots(int system)
        {
            var slots = new[] { -1, -1, -1, -1, -1, -1, -1, -1, -1 };
            // The recipe book places each required ingredient in a real grid slot.
            // Repeated ingredients occupy separate slots rather than a decorative icon.
            int count = 0;
            for (int kind = 0; kind < 3; kind++) count += MaydayRules.Costs[system, kind];
            int start = count <= 3 ? 3 + (3 - count) / 2 : 0;
            for (int kind = 0, slot = start; kind < 3; kind++)
                for (int n = 0; n < MaydayRules.Costs[system, kind] && slot < slots.Length; n++) slots[slot++] = kind;
            return slots;
        }

        void RepairPanel()
        {
            var aircraft = session.State.aircraft;
            int system = SelectedSystem;
            session.RepairSelection = system;
            float health = aircraft.health[system];
            bool working = session.IsCraftingRepair(system);
            bool reachable = session.TryFindRepairSite(session.LocalActor, system, out _);
            float progress = session.RepairProgress(system);
            string issue = session.RepairIssue(system);
            Label(550, 221, 770, 35, "기체 정비 / " + MaydayRules.Systems[system], 22, cream, true);
            Label(1386, 223, 318, 31, aircraft.airborne ? "IN FLIGHT / 상한 60" : aircraft.afloat ? "ON THE WATER / 상한 100" : "ON THE GROUND / 상한 100", 15, muted);
            Fill(532, 268, 1208, 402, inset);
            Icon(562, 299, 104, system + 3);
            Label(700, 294, 460, 48, MaydayRules.Systems[system] + " 상태", 29, cream, true);
            Label(700, 349, 380, 45, health.ToString("0") + " / 100", 31, health < 40 ? orange : green, true);
            Fill(566, 434, 600, 15, border);
            Fill(566, 434, 600 * health / 100, 15, health < 40 ? orange : green);
            float result = MaydayRules.RepairResult(health, aircraft.airborne);
            Label(566, 471, 600, 32, "수리 후 " + result.ToString("0") + " / 100     ·     소요 " + MaydaySession.KitRepairDuration(system).ToString("0") + "초", 19, cream);
            Label(566, 518, 600, 120, session.RepairLocationHint(system) + "\n기체의 균열과 파손을 살펴보고 E로 수리합니다.\n망치는 해당 부위에 닿으며 R로 중단합니다.", 18, muted);
            Label(1204, 294, 480, 36, kitNames[system] + "  × " + session.RepairKitCount(system), 23, cream, true);
            Label(1204, 343, 480, 60, system == 4 ? "동체는 공급 차단 없이 수리할 수 있습니다." : aircraft.isolated[system] ? "공급 차단 중 · 수리 완료 시 재개됩니다." : "수리를 시작하면 공급을 자동으로 차단하고 완료 후 재개합니다.", 18, muted);
            string supplyAction = aircraft.isolated[system] ? "공급 수동 재개" :
                system == 0 ? "엔진 공급 차단 · 주유 준비" : MaydayRules.Systems[system] + " 공급 수동 차단";
            if (system != 4 && Button(1204, 423, 480, 58, supplyAction, false, !working && !session.IsRepairing(session.LocalActor)))
                session.Submit(new PlayerCommand { action = "isolate-ui", value = system });
            if (working)
            {
                bool ownsJob = session.OwnsCraftingRepair(system);
                string caption = ownsJob ? "수리 취소 · 키트 유지   " + Mathf.RoundToInt(progress * 100) + "%" : "동료가 정비 중 · " + Mathf.RoundToInt(progress * 100) + "%";
                if (Button(1204, 530, 480, 62, caption, false, ownsJob))
                    session.Submit(new PlayerCommand { action = "cancel-repair" });
                Fill(1204, 597, 480, 5, border);
                Fill(1204, 597, 480 * progress, 5, green);
                Label(1204, 619, 480, 31, ownsJob ? "TAB으로 닫아도 계속 수리합니다. 완료 시 1개 사용." : "동료의 작업이 끝날 때까지 기다리세요.", 16, green);
            }
            else
            {
                if (!reachable)
                {
                    if (Button(1204, 530, 480, 62, "손상 부위 찾기", true, !session.IsRepairing(session.LocalActor)))
                    { session.RepairSelection = system; session.CloseCrafting(); }
                    Label(1204, 607, 480, 56, "기체의 균열과 변형을 살펴보세요. 해당 부위에 가까이 가면 키트를 사용할 수 있습니다.", 17, muted);
                }
                else
                {
                    if (Button(1204, 530, 480, 62, "키트 사용 · 수리 시작", true, string.IsNullOrEmpty(issue)))
                        session.Submit(new PlayerCommand { action = "repair-kit", value = system });
                    Label(1204, 607, 480, 56, string.IsNullOrEmpty(issue) ? "해당 부위를 망치로 수리하며 완료 시 키트 1개를 사용합니다." : issue, 17, string.IsNullOrEmpty(issue) ? muted : orange);
                }
            }
        }

        void Inventory()
        {
            Label(550, 697, 680, 35, "가방", 23, cream, true);
            Label(914, 704, 788, 29, "개인 재료 / 키트    ·    키트 선택 → 손상 부위 관찰 → 해당 부위에서 사용", 16, muted);
            Fill(532, 746, 1208, 145, inset);
            for (int slot = 0; slot < 8; slot++)
            {
                float x = 558 + slot * 145;
                string amount = slot < 3 ? session.CraftingAmount(slot).ToString("0.#") : session.RepairKitCount(slot - 3).ToString();
                Slot(x, 760, 104, slot, amount, false);
                Label(x - 8, 867, 128, 24, slot < 3 ? MaydayRules.Items[slot] : MaydayRules.Systems[slot - 3] + " 키트", 14, muted, false, TextAnchor.MiddleCenter);
                if (slot >= 3 && GUI.Button(new Rect(x, 760, 104, 104), new GUIContent("", "손상된 기체 부위를 살펴보고 가까이에서 키트를 사용하세요"), GUIStyle.none))
                { SelectedSystem = slot - 3; RepairTab = true; session.RepairSelection = SelectedSystem; }
            }
            var held = session.Item(session.LocalActor.held);
            if (held != null && held.kind >= 0 && held.kind < 3)
            {
                if (Button(180, 911, 300, 41, "손의 재료를 가방에 넣기", false, !session.IsRepairing(session.LocalActor)))
                    session.Submit(new PlayerCommand { action = "store-material" });
            }
        }

        void Slot(float x, float y, float size, int kind, string amount, bool missing)
        {
            Fill(x, y, size, size, missing ? new Color(.55f, .29f, .18f) : border);
            Fill(x + 3, y + 3, size - 6, size - 6, new(.08f, .14f, .15f));
            Fill(x + 3, y + 3, size - 6, 3, new(.018f, .042f, .047f));
            if (kind < 0) return;
            Icon(x + size * .21f, y + size * .15f, size * .57f, kind);
            Label(x + 8, y + size - 32, size - 17, 28, amount, 20, missing ? orange : cream, true, TextAnchor.MiddleRight);
        }

        void Icon(float x, float y, float size, int kind)
        {
            // This is a crafting-slot index: materials 0..2, then system kits 3..7.
            var icon = MaydayPropLibrary.Icon(kind);
            if (icon)
            {
                Color previousColor = GUI.color;
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(x, y, size, size), icon, ScaleMode.ScaleToFit, true);
                GUI.color = previousColor;
                return;
            }
            void P(float px, float py, float pw, float ph, Color color) => Fill(x + px * size, y + py * size, pw * size, ph * size, color);
            Color shadow = new(.02f, .04f, .04f);
            if (kind == 0)
            {
                P(.10f, .32f, .79f, .53f, shadow); P(.14f, .26f, .70f, .49f, new(.57f, .67f, .69f));
                P(.22f, .17f, .56f, .10f, new(.80f, .87f, .87f)); P(.14f, .27f, .10f, .39f, new(.73f, .81f, .82f));
                P(.28f, .43f, .39f, .06f, new(.41f, .52f, .56f));
            }
            else if (kind == 1)
            {
                P(.12f, .14f, .79f, .74f, shadow); P(.16f, .10f, .70f, .72f, new(.25f, .59f, .47f));
                for (int i = 0; i < 3; i++) { P(.27f + i * .19f, .02f, .07f, .13f, orange); P(.27f + i * .19f, .80f, .07f, .13f, orange); }
                P(.34f, .31f, .34f, .28f, new(.08f, .20f, .21f)); P(.43f, .18f, .05f, .13f, green); P(.62f, .59f, .05f, .15f, green);
            }
            else if (kind == 2)
            {
                P(.30f, .28f, .43f, .64f, shadow); P(.26f, .24f, .43f, .61f, new(.83f, .72f, .51f));
                P(.37f, .06f, .19f, .20f, muted); P(.31f, .41f, .33f, .23f, orange); P(.36f, .47f, .23f, .05f, cream);
            }
            else
            {
                P(.08f, .25f, .86f, .64f, shadow); P(.07f, .19f, .84f, .61f, new(.50f, .34f, .22f));
                P(.12f, .15f, .74f, .16f, orange); P(.30f, .04f, .39f, .10f, new(.76f, .82f, .78f));
                P(.35f, .09f, .29f, .09f, inset); P(.42f, .28f, .13f, .16f, cream);
                Label(x + size * .12f, y + size * .48f, size * .73f, size * .24f, systemCodes[Mathf.Clamp(kind - 3, 0, 4)], Mathf.Max(10, Mathf.RoundToInt(size * .18f)), cream, true, TextAnchor.MiddleCenter);
            }
        }

        bool Button(float x, float y, float width, float height, string caption, bool primary = false, bool enabled = true)
        {
            bool priorEnabled = GUI.enabled;
            GUI.enabled = enabled && priorEnabled;
            GUI.backgroundColor = primary ? new(.62f, .29f, .13f) : new(.12f, .23f, .25f);
            bool pressed = GUI.Button(new Rect(x, y, width, height), caption, button);
            GUI.backgroundColor = Color.white;
            GUI.enabled = priorEnabled;
            return pressed;
        }

        void Fill(float x, float y, float width, float height, Color color)
        { GUI.color = color; GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture); GUI.color = Color.white; }

        void Label(float x, float y, float width, float height, string caption, int size, Color color, bool bold = false, TextAnchor alignment = TextAnchor.UpperLeft)
        {
            text.fontSize = size; text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; text.normal.textColor = color; text.alignment = alignment;
            GUI.Label(new Rect(x, y, width, height), caption, text);
        }
    }
}
