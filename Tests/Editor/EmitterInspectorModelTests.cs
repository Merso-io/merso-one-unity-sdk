using System.Collections.Generic;
using NUnit.Framework;

namespace Merso.One.Tests
{
    /// <summary>
    /// Grouped event labels, the dynamic-field rule and missing required fields.
    /// These do not open the inspector window.
    /// </summary>
    public class EmitterInspectorModelTests
    {
        [Test]
        public void Choices_GroupEventsByType()
        {
            var options = Merso.One.Editor.EmitterInspectorModel.Choices;

            Assert.AreEqual(CatalogDefinitions.Events.Count + 1, options.Count);
            Assert.AreEqual(CatalogEventId.Custom, options[0].Id);
            Assert.AreEqual("Custom", options[0].Label);
            AssertContiguous("Session/");
            AssertContiguous("Behavioral/");
            AssertContiguous("Progression/");
            AssertContiguous("Transactional/");
            Assert.Less(First("Session/"), First("Behavioral/"));
            Assert.Less(First("Behavioral/"), First("Progression/"));
            Assert.Less(First("Progression/"), First("Transactional/"));
        }

        [Test]
        public void Index_RoundTripsCatalogEventId()
        {
            var options = Merso.One.Editor.EmitterInspectorModel.Choices;
            for (var i = 0; i < options.Count; i++)
            {
                var id = options[i].Id;
                Assert.AreEqual(i, Merso.One.Editor.EmitterInspectorModel.IndexOf(id), id.ToString());
                Assert.AreEqual(id, Merso.One.Editor.EmitterInspectorModel.IdAt(i));
                Assert.AreEqual((int)id, Merso.One.Editor.EmitterInspectorModel.EnumValueIndex(id), id.ToString());
            }
        }

        [Test]
        public void SetSingleDynamic_ClearsTheOthers()
        {
            var fields = new List<FieldValue>
            {
                new FieldValue { isDynamic = true },
                new FieldValue(),
                new FieldValue { isDynamic = true },
            };

            Merso.One.Editor.EmitterInspectorModel.SetSingleDynamic(fields, 1);

            Assert.IsFalse(fields[0].isDynamic);
            Assert.IsTrue(fields[1].isDynamic);
            Assert.IsFalse(fields[2].isDynamic);
        }

        [Test]
        public void MissingRequired_ReportsEmptyTextEnumAndCurrency()
        {
            var fields = new List<FieldValue>
            {
                new FieldValue { name = "level_id", type = CatalogFieldType.String, required = true, stringValue = " " },
                new FieldValue { name = "reason", type = CatalogFieldType.Enum, required = true, stringValue = "" },
                new FieldValue { name = "currency", type = CatalogFieldType.Currency, required = true, stringValue = "" },
                new FieldValue { name = "attempt_no", type = CatalogFieldType.Int, required = true },
                new FieldValue { name = "note", type = CatalogFieldType.String, required = false, stringValue = "" },
            };

            CollectionAssert.AreEqual(
                new[] { "level_id", "reason", "currency" },
                Merso.One.Editor.EmitterInspectorModel.MissingRequired(fields));
        }

        [Test]
        public void CurrencyPopup_MapsKnownCodesAndFreeText()
        {
            Assert.AreEqual(0, Merso.One.Editor.EmitterInspectorModel.CurrencyPopupIndex("usd"));
            Assert.AreEqual(1, Merso.One.Editor.EmitterInspectorModel.CurrencyPopupIndex("EUR"));
            Assert.AreEqual(-1, Merso.One.Editor.EmitterInspectorModel.CurrencyPopupIndex("  "));
            Assert.AreEqual(
                Merso.One.Editor.EmitterInspectorModel.OtherCurrencyIndex,
                Merso.One.Editor.EmitterInspectorModel.CurrencyPopupIndex("CAD"));
            Assert.IsTrue(Merso.One.Editor.EmitterInspectorModel.IsIsoCurrency("eur"));
            Assert.IsFalse(Merso.One.Editor.EmitterInspectorModel.IsIsoCurrency("US"));
        }

        static int First(string prefix)
        {
            var options = Merso.One.Editor.EmitterInspectorModel.Choices;
            for (var i = 0; i < options.Count; i++)
            {
                if (options[i].Label.StartsWith(prefix))
                {
                    return i;
                }
            }

            return -1;
        }

        static void AssertContiguous(string prefix)
        {
            var options = Merso.One.Editor.EmitterInspectorModel.Choices;
            var started = false;
            var finished = false;
            var count = 0;
            for (var i = 0; i < options.Count; i++)
            {
                if (options[i].Label.StartsWith(prefix))
                {
                    Assert.IsFalse(finished, prefix + " is split");
                    started = true;
                    count++;
                }
                else if (started)
                {
                    finished = true;
                }
            }

            Assert.Greater(count, 0, prefix);
        }
    }
}
