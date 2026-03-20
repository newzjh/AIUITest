using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using System;

public class UIToolkitAnimatorDemo : EditorWindow
{
    [MenuItem("Tools/UI Toolkit Animator Demo")]
    public static void ShowExample()
    {
        UIToolkitAnimatorDemo wnd = GetWindow<UIToolkitAnimatorDemo>();
        wnd.titleContent = new GUIContent("UI Animator");
        wnd.minSize = new Vector2(400, 600);
    }

    private VisualElement _targetBox;
    private Label _boxLabel;
    private VisualElement _container;

    public void CreateGUI()
    {
        VisualElement root = rootVisualElement;
        root.style.paddingTop = 10;
        root.style.paddingBottom = 10;
        root.style.paddingLeft = 10;
        root.style.paddingRight = 10;

        Label title = new Label("UI Toolkit Full Animation Showcase");
        title.style.fontSize = 18;
        title.style.unityFontStyleAndWeight = FontStyle.Bold;
        title.style.marginBottom = 10;
        root.Add(title);

        _container = new VisualElement();
        _container.style.height = 200;
        _container.style.backgroundColor = new Color(0.2f, 0.2f, 0.2f);
        _container.style.alignItems = Align.Center;
        _container.style.justifyContent = Justify.Center;
        _container.style.marginBottom = 10;
        _container.style.overflow = Overflow.Hidden; 
        root.Add(_container);

        _targetBox = new VisualElement();
        _targetBox.style.width = 150;
        _targetBox.style.height = 100;
        _targetBox.style.backgroundColor = new Color(0.3f, 0.6f, 0.9f);
        _targetBox.style.borderTopLeftRadius = 10;
        _targetBox.style.borderTopRightRadius = 10;
        _targetBox.style.borderBottomLeftRadius = 10;
        _targetBox.style.borderBottomRightRadius = 10;
        
        _boxLabel = new Label("Animate Me!");
        _boxLabel.style.color = Color.white;
        _boxLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
        _boxLabel.style.fontSize = 14;
        _targetBox.Add(_boxLabel);
        _targetBox.style.alignItems = Align.Center;
        _targetBox.style.justifyContent = Justify.Center;

        _container.Add(_targetBox);

        ScrollView scroll = new ScrollView();
        scroll.style.flexGrow = 1;
        root.Add(scroll);

        VisualElement buttonGrid = new VisualElement();
        buttonGrid.style.flexDirection = FlexDirection.Row;
        buttonGrid.style.flexWrap = Wrap.Wrap;
        scroll.Add(buttonGrid);

        foreach (UIAnimType animType in Enum.GetValues(typeof(UIAnimType)))
        {
            Button btn = new Button(() => PlayAnim(animType));
            btn.text = animType.ToString();
            btn.style.width = 140;
            btn.style.height = 25;
            btn.style.marginBottom = 5;
            btn.style.marginRight = 5;
            buttonGrid.Add(btn);
        }
        
        Button resetBtn = new Button(ResetBox);
        resetBtn.text = "Reset Target Box";
        resetBtn.style.marginTop = 15;
        resetBtn.style.height = 40;
        resetBtn.style.backgroundColor = new Color(0.6f, 0.3f, 0.3f);
        scroll.Add(resetBtn);
    }

    private void PlayAnim(UIAnimType type)
    {
        ResetBox();

        // 针对不同类型的动效，可能需要应用到不同的目标上
        if (type == UIAnimType.Typewriter || type == UIAnimType.TextPopIn || type == UIAnimType.TextColorGradient || type == UIAnimType.NumberCountUp)
        {
            _boxLabel.PlayAnimation(type, 1500);
        }
        else
        {
            _targetBox.PlayAnimation(type, 800);
        }
    }

    private void ResetBox()
    {
        _targetBox.StopCustomAnimation();
        _boxLabel.StopCustomAnimation();

        // 清理由于某些动效产生的子元素 (如 Ripple, GradientFlow)
        for (int i = _targetBox.childCount - 1; i >= 0; i--)
        {
            var child = _targetBox[i];
            if (child != _boxLabel)
            {
                _targetBox.RemoveAt(i);
            }
        }

        // 恢复 Target Box 基础属性
        _targetBox.style.opacity = 1f;
        _targetBox.style.translate = new Translate(0, 0);
        _targetBox.style.scale = new Scale(new Vector2(1, 1));
        _targetBox.style.rotate = new Rotate(new Angle(0, AngleUnit.Degree));
        _targetBox.style.transformOrigin = new TransformOrigin(new Length(50, LengthUnit.Percent), new Length(50, LengthUnit.Percent));
        _targetBox.style.backgroundColor = new Color(0.3f, 0.6f, 0.9f);
        _targetBox.style.unityBackgroundImageTintColor = Color.white;

        // 恢复 Label 基础属性
        _boxLabel.text = "Animate Me!";
        _boxLabel.style.color = Color.white;
        _boxLabel.style.scale = new Scale(new Vector2(1, 1));
    }
}
