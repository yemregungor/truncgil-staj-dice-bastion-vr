using System.Collections.Generic;
using DiceSiege.Core;
using DiceSiege.Economy;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// 59 (Design Session #59, K2): Hangar'ın GOALS sekmesi. Başarımların listesi (ad, ne istediği, ödül, ilerleme / tamam). Mantık
    /// GoalSystem'de (ilerleme kayıttan türetilir); bu sınıf yalnız kurar ve yeniler (HangarScreen çağırır).
    /// </summary>
    public class GoalsPanel
    {
        private class Row
        {
            public GoalSystem.Goal Goal;
            public VisualElement Root;
            public Label Title, Text, Progress;
        }

        private readonly GoalSystem _goals;
        private readonly List<Row> _rows = new List<Row>(24);

        public GoalsPanel(GoalSystem goals)
        {
            _goals = goals;
        }

        public int RowCount => _rows.Count;

        public void Build(VisualElement page)
        {
            page.Clear();
            _rows.Clear();
            var scroll = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden
            };
            scroll.AddToClassList("market__scroll");
            scroll.AddToClassList("hangar__scroll");
            page.Add(scroll);
            foreach (var g in _goals.Goals)
            {
                var r = new Row { Goal = g, Root = new VisualElement() };
                r.Root.AddToClassList("hgoal");
                var text = new VisualElement { pickingMode = PickingMode.Ignore };
                text.AddToClassList("hgoal__text");
                r.Title = new Label(Loc.TU(g.Title)) { pickingMode = PickingMode.Ignore };
                r.Title.AddToClassList("hgoal__title");
                string desc = Loc.T(g.Text);
                r.Text = new Label(desc) { pickingMode = PickingMode.Ignore };
                r.Text.AddToClassList("hgoal__desc");
                text.Add(r.Title);
                text.Add(r.Text);
                r.Root.Add(text);
                r.Progress = new Label { pickingMode = PickingMode.Ignore };
                r.Progress.AddToClassList("hgoal__progress");
                r.Root.Add(r.Progress);
                scroll.Add(r.Root);
                _rows.Add(r);
            }
        }

        public void Refresh()
        {
            foreach (var r in _rows)
            {
                bool done = _goals.IsDone(r.Goal);
                int p = Mathf.Min(_goals.ProgressOf(r.Goal), r.Goal.Target);
                r.Root.EnableInClassList("hgoal--done", done);
                r.Progress.text = done ? "✔" : Num(p) + "/" + Num(r.Goal.Target);
            }
        }

        public int DoneCount
        {
            get
            {
                int n = 0;
                foreach (var r in _rows) if (_goals.IsDone(r.Goal)) n++;
                return n;
            }
        }

        private static string Num(int n) => n >= 10000 ? (n / 1000) + "K" : n.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
