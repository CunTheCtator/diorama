using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Diorama;

internal sealed class RecordShape
{
    private readonly Type _type;
    private readonly ConstructorInfo _constructor;
    private readonly MemberInfo[] _constructorMembers;
    private readonly MemberInfo[] _settableMembers;

    public IEnumerable<MemberInfo> Members => _constructorMembers.Concat(_settableMembers);

    private RecordShape(Type type, ConstructorInfo constructor, MemberInfo[] constructorMembers, MemberInfo[] settableMembers)
    {
        _type = type;
        _constructor = constructor;
        _constructorMembers = constructorMembers;
        _settableMembers = settableMembers;
    }

    public static RecordShape Find(Type type)
    {
        if (type.IsAbstract || type.IsPointer || typeof(Delegate).IsAssignableFrom(type) || typeof(System.Collections.IEnumerable).IsAssignableFrom(type))
            return null;

        MemberInfo[] members = type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(property => property.CanRead && property.GetIndexParameters().Length == 0)
            .Concat<MemberInfo>(type.GetFields(BindingFlags.Instance | BindingFlags.Public))
            .ToArray();

        foreach (ConstructorInfo constructor in type.GetConstructors().OrderByDescending(constructor => constructor.GetParameters().Length))
        {
            MemberInfo[] matching = constructor.GetParameters().Select(parameter => FindMember(members, parameter)).ToArray();

            if (!matching.Contains(null))
                return Create(type, constructor, matching, members);
        }

        return type.IsValueType ? Create(type, null, Array.Empty<MemberInfo>(), members) : null;
    }

    public static Type GetType(MemberInfo member) => member is PropertyInfo property ? property.PropertyType : ((FieldInfo)member).FieldType;

    public static object GetValue(MemberInfo member, object owner)
    {
        return member is PropertyInfo property ? property.GetValue(owner) : ((FieldInfo)member).GetValue(owner);
    }

    public object Build(Func<MemberInfo, object> getValue)
    {
        object[] arguments = _constructorMembers.Select(getValue).ToArray();
        object result = _constructor is null ? Activator.CreateInstance(_type) : _constructor.Invoke(arguments);

        foreach (MemberInfo member in _settableMembers)
        {
            object value = getValue(member);

            if (member is PropertyInfo property)
                property.SetValue(result, value);
            else
                ((FieldInfo)member).SetValue(result, value);
        }

        return result;
    }

    private static RecordShape Create(Type type, ConstructorInfo constructor, MemberInfo[] constructorMembers, MemberInfo[] members)
    {
        MemberInfo[] settable = members
            .Except(constructorMembers)
            .Where(member => member is PropertyInfo { SetMethod.IsPublic: true } or FieldInfo { IsInitOnly: false })
            .ToArray();

        return constructorMembers.Length + settable.Length == 0 ? null : new RecordShape(type, constructor, constructorMembers, settable);
    }

    private static MemberInfo FindMember(IEnumerable<MemberInfo> members, ParameterInfo parameter)
    {
        return members.FirstOrDefault(member =>
            string.Equals(member.Name, parameter.Name, StringComparison.OrdinalIgnoreCase) && GetType(member) == parameter.ParameterType);
    }
}
