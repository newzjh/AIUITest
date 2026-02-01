using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UXML转UGUI编辑器工具
/// 支持解析UXML文件并生成对应的UGUI层级结构
/// </summary>
public class UxmlToUGUIConverter : EditorWindow
{
    private UnityEngine.UIElements.VisualTreeAsset _uxmlFile;
    private Transform _parentTransform;
    private Vector2 _scrollPos;

    // UXML控件类型到UGUI组件的映射
    private readonly Dictionary<string, Type> _controlTypeMap = new Dictionary<string, Type>()
    {
        { "ui:VisualElement", typeof(RectTransform) },          // 基础容器
        { "ui:Label", typeof(Text) },                           // 文本标签
        { "ui:Button", typeof(UnityEngine.UI.Button) },         // 按钮
        { "ui:TextField", typeof(InputField) },                 // 输入框
        { "ui:Toggle", typeof(Toggle) },                       // 开关
        { "ui:Slider", typeof(Slider) },                       // 滑动条
        { "ui:ScrollView", typeof(ScrollRect) },               // 滚动视图
    };

    // 常用属性映射（UXML属性 -> UGUI属性）
    private readonly Dictionary<string, string> _propertyMap = new Dictionary<string, string>()
    {
        { "name", "name" },
        { "text", "text" },
        { "placeholder-text", "placeholder/Text" },
        { "value", "value" },
        { "min-value", "minValue" },
        { "max-value", "maxValue" },
        { "checked", "isOn" },
    };

    [MenuItem("Tools/UXML转UGUI工具")]
    private static void ShowWindow()
    {
        var window = GetWindow<UxmlToUGUIConverter>();
        window.titleContent = new GUIContent("UXML转UGUI");
        window.minSize = new Vector2(400, 300);
        window.Show();
    }

    private void OnGUI()
    {
        _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("UXML转UGUI配置", EditorStyles.boldLabel);
        EditorGUILayout.Separator();

        // 选择UXML文件
        _uxmlFile = (UnityEngine.UIElements.VisualTreeAsset)EditorGUILayout.ObjectField(
            "UXML文件",
            _uxmlFile,
            typeof(UnityEngine.UIElements.VisualTreeAsset),
            false);

        // 选择父节点
        _parentTransform = (Transform)EditorGUILayout.ObjectField(
            "生成父节点",
            _parentTransform,
            typeof(Transform),
            true);

        EditorGUILayout.Separator();

        // 生成按钮
        GUI.enabled = _uxmlFile != null && _parentTransform != null;
        if (GUILayout.Button("生成UGUI层级", GUILayout.Height(30)))
        {
            ConvertUxmlToUGUI();
        }
        GUI.enabled = true;

        EditorGUILayout.EndScrollView();
    }

    /// <summary>
    /// 核心转换方法：解析UXML并生成UGUI
    /// </summary>
    private void ConvertUxmlToUGUI()
    {
        try
        {
            // 创建XML文档
            var xmlDoc = new XmlDocument();
            var path = Application.dataPath + AssetDatabase.GetAssetPath(_uxmlFile).Substring(6);
            var xmltext = System.IO.File.ReadAllText(path);
            xmlDoc.LoadXml(xmltext);

            // 获取根节点
            XmlNode rootNode = xmlDoc.DocumentElement;
            if (rootNode == null)
            {
                EditorUtility.DisplayDialog("错误", "UXML文件根节点为空", "确定");
                return;
            }

            // 开始递归生成UGUI层级
            GenerateUGUIElement(rootNode, _parentTransform);

            EditorUtility.DisplayDialog("成功", "UGUI层级生成完成", "确定");
        }
        catch (Exception e)
        {
            EditorUtility.DisplayDialog("错误", $"转换失败：{e.Message}", "确定");
            Debug.LogError($"UXML转UGUI失败：{e.StackTrace}");
        }
    }

    /// <summary>
    /// 递归生成UGUI元素
    /// </summary>
    /// <param name="xmlNode">当前XML节点</param>
    /// <param name="parentTrans">父物体Transform</param>
    private void GenerateUGUIElement(XmlNode xmlNode, Transform parentTrans)
    {
        if (xmlNode.NodeType != XmlNodeType.Element) return;

        // 1. 创建基础GameObject
        string elementName = xmlNode.Attributes["name"]?.Value ?? xmlNode.Name.Split(':')[1];
        GameObject uiObj = new GameObject(elementName);
        uiObj.transform.SetParent(parentTrans, false);

        // 2. 添加RectTransform（所有UGUI元素必备）
        RectTransform rectTrans = uiObj.GetComponent<RectTransform>();
        if (rectTrans == null) rectTrans = uiObj.AddComponent<RectTransform>();

        // 3. 设置基础布局属性
        SetRectTransformProperties(xmlNode, rectTrans);

        // 4. 根据控件类型添加对应UGUI组件
        AddUGUIComponents(xmlNode, uiObj);

        // 5. 设置组件属性
        SetComponentProperties(xmlNode, uiObj);

        // 6. 递归处理子节点
        foreach (XmlNode childNode in xmlNode.ChildNodes)
        {
            GenerateUGUIElement(childNode, rectTrans);
        }
    }

    /// <summary>
    /// 设置RectTransform属性
    /// </summary>
    private void SetRectTransformProperties(XmlNode xmlNode, RectTransform rectTrans)
    {
        // 解析位置和尺寸属性（示例：支持常见的layout属性）
        string width = xmlNode.Attributes["width"]?.Value ?? "100";
        string height = xmlNode.Attributes["height"]?.Value ?? "50";
        string x = xmlNode.Attributes["x"]?.Value ?? "0";
        string y = xmlNode.Attributes["y"]?.Value ?? "0";

        // 转换数值并设置
        if (float.TryParse(width, out float w)) rectTrans.sizeDelta = new Vector2(w, rectTrans.sizeDelta.y);
        if (float.TryParse(height, out float h)) rectTrans.sizeDelta = new Vector2(rectTrans.sizeDelta.x, h);
        if (float.TryParse(x, out float posX)) rectTrans.anchoredPosition = new Vector2(posX, rectTrans.anchoredPosition.y);
        if (float.TryParse(y, out float posY)) rectTrans.anchoredPosition = new Vector2(rectTrans.anchoredPosition.x, -posY);

        // 设置锚点（默认居中）
        rectTrans.anchorMin = new Vector2(0.5f, 0.5f);
        rectTrans.anchorMax = new Vector2(0.5f, 0.5f);
        rectTrans.pivot = new Vector2(0.5f, 0.5f);
    }

    /// <summary>
    /// 根据UXML控件类型添加对应UGUI组件
    /// </summary>
    private void AddUGUIComponents(XmlNode xmlNode, GameObject uiObj)
    {
        string controlType = xmlNode.Name;

        // 查找对应的UGUI组件类型
        if (_controlTypeMap.TryGetValue(controlType, out Type compType))
        {
            // 添加核心组件
            if (uiObj.GetComponent(compType) == null)
            {
                uiObj.AddComponent(compType);
            }

            // 为按钮添加Text子物体（UGUI Button默认需要Text）
            if (compType == typeof(UnityEngine.UI.Button))
            {
                AddButtonText(uiObj);
            }

            // 为输入框添加占位符
            if (compType == typeof(InputField))
            {
                AddInputFieldPlaceholder(uiObj);
            }
        }
        // 默认添加Image组件（作为背景）
        else if (uiObj.GetComponent<Image>() == null)
        {
            uiObj.AddComponent<Image>();
        }
    }

    /// <summary>
    /// 为Button添加默认Text子物体
    /// </summary>
    private void AddButtonText(GameObject buttonObj)
    {
        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(buttonObj.transform, false);

        Text text = textObj.AddComponent<Text>();
        text.text = buttonObj.name;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.black;

        // 设置Text的RectTransform
        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.sizeDelta = Vector2.zero;
        textRect.anchoredPosition = Vector2.zero;

        // 设置按钮默认样式
        Image buttonImage = buttonObj.GetComponent<Image>();
        if (buttonImage == null) buttonImage = buttonObj.AddComponent<Image>();
        buttonImage.color = new Color(0.8f, 0.8f, 0.8f);
    }

    /// <summary>
    /// 为InputField添加占位符
    /// </summary>
    private void AddInputFieldPlaceholder(GameObject inputObj)
    {
        InputField inputField = inputObj.GetComponent<InputField>();

        // 创建占位符物体
        GameObject placeholderObj = new GameObject("Placeholder");
        placeholderObj.transform.SetParent(inputObj.transform, false);

        Text placeholderText = placeholderObj.AddComponent<Text>();
        placeholderText.text = "请输入...";
        placeholderText.alignment = TextAnchor.MiddleLeft;
        placeholderText.color = new Color(0.5f, 0.5f, 0.5f);

        // 设置占位符RectTransform
        RectTransform placeholderRect = placeholderObj.GetComponent<RectTransform>();
        placeholderRect.anchorMin = Vector2.zero;
        placeholderRect.anchorMax = Vector2.one;
        placeholderRect.sizeDelta = Vector2.zero;
        placeholderRect.anchoredPosition = new Vector2(5, 0);

        // 创建输入文本物体
        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(inputObj.transform, false);

        Text inputText = textObj.AddComponent<Text>();
        inputText.alignment = TextAnchor.MiddleLeft;
        inputText.color = Color.black;

        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.sizeDelta = Vector2.zero;
        textRect.anchoredPosition = new Vector2(5, 0);

        // 关联InputField组件
        inputField.textComponent = inputText;
        inputField.placeholder = placeholderText;
        inputField.text = "";
    }

    /// <summary>
    /// 设置UGUI组件属性
    /// </summary>
    private void SetComponentProperties(XmlNode xmlNode, GameObject uiObj)
    {
        // 遍历所有属性
        foreach (XmlAttribute attr in xmlNode.Attributes)
        {
            if (_propertyMap.TryGetValue(attr.Name, out string uguiProp))
            {
                // 处理不同组件的属性
                SetSingleProperty(uiObj, uguiProp, attr.Value);
            }
        }
    }

    /// <summary>
    /// 设置单个组件属性
    /// </summary>
    private void SetSingleProperty(GameObject uiObj, string propPath, string value)
    {
        // 处理Text组件的text属性
        if (propPath == "text" && uiObj.GetComponent<Text>())
        {
            uiObj.GetComponent<Text>().text = value;
        }
        // 处理Button的文本（子物体Text）
        else if (propPath == "text" && uiObj.GetComponent<UnityEngine.UI.Button>())
        {
            Text buttonText = uiObj.transform.Find("Text")?.GetComponent<Text>();
            if (buttonText != null) buttonText.text = value;
        }
        // 处理InputField的placeholder文本
        else if (propPath == "placeholder/Text")
        {
            Text placeholder = uiObj.transform.Find("Placeholder")?.GetComponent<Text>();
            if (placeholder != null) placeholder.text = value;
        }
        // 处理Toggle的isOn属性
        else if (propPath == "isOn" && uiObj.GetComponent<Toggle>())
        {
            uiObj.GetComponent<Toggle>().isOn = bool.Parse(value);
        }
        // 处理Slider的数值属性
        else if (propPath == "value" && uiObj.GetComponent<Slider>())
        {
            if (float.TryParse(value, out float val))
            {
                uiObj.GetComponent<Slider>().value = val;
            }
        }
    }
}