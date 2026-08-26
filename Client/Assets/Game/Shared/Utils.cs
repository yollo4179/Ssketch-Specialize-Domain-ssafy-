using System;
using UnityEngine;

public static class Utils
{
    //Root :최상위 부모 GO, childNmae(자식 UI의 이름, recursive, true== 자손 , false == 자식)
    
    public static T FindChild<T>(GameObject root, string childName = null, bool recursive = false)
        where T : UnityEngine.Object
    {
        if (root == null)
        {
            return null;
        }

        if (!recursive)
        {
            //자식 먼저 검색
            for (int i = 0; i < root.transform.childCount; i++)
            {
                Transform child = root.transform.GetChild(i);
                if (!string.IsNullOrEmpty(childName) && child.name != childName) 
                {
                    //이름이 비어있지 않고 내가 찾는게 아니다. -> 다음
                    continue;
                }

                T component = child.GetComponent<T>();
                if (component != null)
                {
                    return component;
                }
                //찾았다.
            }

            return null;
        }
        //자손 검색 (재귀를 이미 제공) GetComponentsInChildren(자손검색을 을 배열로 제공) dfs 순서로 채워줌
        T[] children = root.GetComponentsInChildren<T>(true);
        foreach (T child in children)
        {
            if ( string.IsNullOrEmpty(childName) || child.name == childName)
            {
                return child;
            }
        }

        return null;
    }

    public static GameObject FindChild(
        GameObject root,
        string childName = null,
        bool recursive = false)
    {
        Transform child = FindChild<Transform>(root, childName, recursive);
        return child != null ? child.gameObject : null;
    }

    public static T GetOrAddComponent<T>(GameObject target) where T : Component
    {
        if (target == null)
        {
            throw new ArgumentNullException(
                nameof(target), "대상 오브젝트가 전달되지 않았습니다.");
        }

        T component = target.GetComponent<T>();
        return component != null ? component : target.AddComponent<T>();
    }
}
