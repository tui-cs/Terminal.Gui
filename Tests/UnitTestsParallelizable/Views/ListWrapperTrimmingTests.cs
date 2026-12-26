using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace ViewsTests;

/// <summary>
///     Guards the annotations that keep item properties available to <see cref="ListView.ColumnHeader.MemberName"/> when an
///     app is trimmed or published with Native AOT.
/// </summary>
public class ListWrapperTrimmingTests
{
    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (typeof (ListWrapper<>))]
    [InlineData (typeof (ListView<>))]
    public void Item_Type_Preserves_Public_Properties (Type genericType) => AssertPreservesPublicProperties (genericType.GetGenericArguments () [0]);

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (nameof (ListView.SetSource))]
    [InlineData (nameof (ListView.SetSourceAsync))]
    public void SetSource_Item_Type_Preserves_Public_Properties (string methodName)
    {
        MethodInfo method = typeof (ListView).GetMethod (methodName)!;

        AssertPreservesPublicProperties (method.GetGenericArguments () [0]);
    }

    private static void AssertPreservesPublicProperties (Type genericArgument)
    {
        DynamicallyAccessedMembersAttribute? attribute = genericArgument.GetCustomAttribute<DynamicallyAccessedMembersAttribute> ();

        Assert.NotNull (attribute);
        Assert.True (attribute.MemberTypes.HasFlag (DynamicallyAccessedMemberTypes.PublicProperties));
    }
}
