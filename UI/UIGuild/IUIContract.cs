using UnityEngine;

namespace UIGuild
{
    public interface IUIContract
    {
        UILayer UILayer { get; set; }

        bool IsEscapable { get; }

        Transform Transform { get; }
        GameObject GameObject { get; }

        void Open();

        void Close();

        void Refresh();

        bool TryInterceptCancel() => false;
    }
}