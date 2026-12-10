using FluentAssertions;
using NUnit.Framework;
using StatisticsAnalysisTool.Common;
using StatisticsAnalysisTool.Models;
using StatisticsAnalysisTool.Models.ItemsJsonModel;

namespace StatisticsAnalysisTool.UnitTests.Common;

[TestFixture]
public class ItemTrashClassifierTests
{
    [Test]
    public void IsTrash_NullItem_ReturnsFalse()
    {
        ItemTrashClassifier.IsTrash(null).Should().BeFalse("un item desconocido no es basura: hay que conservarlo en el registro");
    }

    [Test]
    public void IsTrash_UniqueNameContainsTrash_ReturnsTrue()
    {
        var item = new Item { Index = 512, UniqueName = "T5_TRASH" };

        ItemTrashClassifier.IsTrash(item).Should().BeTrue();
    }

    [Test]
    public void IsTrash_UniqueNameWithoutTrash_ReturnsFalse()
    {
        var item = new Item { Index = 513, UniqueName = "T5_SHOES_LEATHER_ROYAL" };

        ItemTrashClassifier.IsTrash(item).Should().BeFalse();
    }

    [Test]
    public void IsTrash_ShopSubCategoryIsTrash_ReturnsTrue()
    {
        var item = new Item
        {
            Index = 514,
            UniqueName = "T5_MISC_BAG",
            FullItemInformation = new SimpleItem { ShopSubCategory1 = "trash" }
        };

        ItemTrashClassifier.IsTrash(item).Should().BeTrue("el registro y la UI deben usar la misma definicion de basura");
    }

    [Test]
    public void IsTrashByIndex_UnknownIndex_ReturnsFalse()
    {
        ItemTrashClassifier.IsTrashByIndex(int.MaxValue).Should().BeFalse();
    }
}
