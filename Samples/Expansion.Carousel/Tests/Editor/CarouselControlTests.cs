using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnityRFramework.Expansion.Editor.Tests
{
    public sealed class CarouselControlTests
    {
        private RectTransform root;

        [SetUp]
        public void BuildPanel()
        {
            root = (RectTransform)new GameObject("TestPanel", typeof(RectTransform), typeof(Canvas)).transform;
            CarouselMenu.Build(root);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root.gameObject);

        [Test]
        public void DragSnapsBackOrMovesOnePageAndIgnoresOtherFingers()
        {
            root.sizeDelta = new Vector2(600, 360);
            var list = root.GetComponentInChildren<PagedCarousel>();
            using (var settings = new UnityEditor.SerializedObject(list))
            {
                settings.FindProperty("snapSeconds").floatValue = 0;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            list.SetItemCount(3, (_, __) => { });
            var data = new PointerEventData(null) { pointerId = 7, position = new Vector2(300, 100) };
            list.OnBeginDrag(data);
            data.position -= Vector2.right * 12;
            list.OnDrag(data);
            list.OnEndDrag(data);
            Assert.AreEqual(0, list.CurrentIndex);
            list.OnBeginDrag(data);
            data.position -= Vector2.right * 220;
            list.OnDrag(data);
            list.OnEndDrag(new PointerEventData(null) { pointerId = 9 });
            Assert.AreEqual(0, list.CurrentIndex);
            list.OnEndDrag(data);
            Assert.AreEqual(1, list.CurrentIndex);
        }

        [Test]
        public void EmptySingleAndLargeListsReuseThreeViews()
        {
            var list = root.GetComponentInChildren<PagedCarousel>();
            int calls = 0;
            void Bind(int index, GameObject view) { calls++; view.name = index.ToString(); }
            list.SetItemCount(0, null);
            Assert.AreEqual(-1, list.CurrentIndex);
            list.SetItemCount(1, Bind);
            list.Next();
            Assert.AreEqual(0, list.CurrentIndex);
            list.SetItemCount(10000, Bind);
            list.JumpTo(9999);
            Assert.AreEqual(4, list.transform.childCount);
            Assert.AreEqual(7, calls);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => list.JumpTo(10000));
            var settings = new UnityEditor.SerializedObject(list);
            settings.FindProperty("snapSeconds").floatValue = 0;
            settings.ApplyModifiedPropertiesWithoutUndo();
            list.Next();
            Assert.AreEqual(0, list.CurrentIndex);
            Assert.AreEqual(8, calls);
            list.Previous();
            Assert.AreEqual(9999, list.CurrentIndex);
            Assert.AreEqual(4, list.transform.childCount);
            settings.Update();
            settings.FindProperty("loop").boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();
            list.Refresh();
            list.Next();
            Assert.AreEqual(9999, list.CurrentIndex);
        }
    }
}
