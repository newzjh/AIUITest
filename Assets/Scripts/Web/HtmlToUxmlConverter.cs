using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HtmlAgilityPack;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// HTML+CSS to UIToolkit UXML/VisualElement converter
/// Supports basic HTML tag mapping + CSS style mapping
/// </summary>
public class HtmlToUxmlConverter
{
    // HTML tag to UIToolkit VisualElement type mapping
    private static readonly Dictionary<string, Type> HtmlTagToVisualElementType = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
    {
        { "div", typeof(VisualElement) },
        { "span", typeof(Label) },
        { "p", typeof(Label) },
        { "h1", typeof(Label) },
        { "h2", typeof(Label) },
        { "h3", typeof(Label) },
        { "h4", typeof(Label) },
        { "h5", typeof(Label) },
        { "h6", typeof(Label) },
        { "img", typeof(Image) },
        { "button", typeof(Button) },
        { "input", typeof(TextField) },
        { "a", typeof(Button) },
        { "ul", typeof(VisualElement) },
        { "li", typeof(Label) },
        { "table", typeof(VisualElement) },
        { "tr", typeof(VisualElement) },
        { "td", typeof(Label) },
        { "header", typeof(VisualElement) },
        { "nav", typeof(VisualElement) },
        { "section", typeof(VisualElement) },
        { "form", typeof(VisualElement) },
        { "label", typeof(Label) },
        { "textarea", typeof(TextField) }
        // Add more HTML tag mappings as needed
    };

    // HTML tag to default CSS display value mapping
    private static readonly Dictionary<string, string> HtmlTagToDefaultDisplay = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        // Block-level elements
        { "div", "block" },
        { "p", "block" },
        { "h1", "block" },
        { "h2", "block" },
        { "h3", "block" },
        { "h4", "block" },
        { "h5", "block" },
        { "h6", "block" },
        { "ul", "block" },
        { "ol", "block" },
        { "li", "list-item" },
        { "table", "table" },
        { "tr", "table-row" },
        { "td", "table-cell" },
        { "th", "table-cell" },
        { "header", "block" },
        { "nav", "block" },
        { "section", "block" },
        { "article", "block" },
        { "footer", "block" },
        { "form", "block" },
        { "hr", "block" },
        { "pre", "block" },
        { "blockquote", "block" },
        { "address", "block" },
        { "main", "block" },
        { "aside", "block" },
        { "figure", "block" },
        { "figcaption", "block" },
        
        // Inline elements
        { "span", "inline" },
        { "a", "inline" },
        { "img", "inline-block" },
        { "button", "inline-block" },
        { "input", "inline-block" },
        { "label", "inline" },
        { "textarea", "inline-block" },
        { "br", "inline" },
        { "em", "inline" },
        { "strong", "inline" },
        { "i", "inline" },
        { "b", "inline" },
        { "u", "inline" },
        { "s", "inline" },
        { "code", "inline" },
        { "var", "inline" },
        { "kbd", "inline" },
        { "sup", "inline" },
        { "sub", "inline" },
        { "q", "inline" },
        { "cite", "inline" },
        { "dfn", "inline" },
        { "abbr", "inline" },
        { "time", "inline" },
        { "small", "inline" },
        { "mark", "inline" },
        { "ruby", "inline" },
        { "rt", "inline" },
        { "rp", "inline" },
        
        // Default to block for unknown elements
        { "unknown", "block" }
    };

    /// <summary>
    /// ConvertedVisualTree class to store per-conversion state for parallel processing
    /// </summary>
    private class ConvertedVisualTree
    {
        // Store HTML tag to VisualElement mapping
        public Dictionary<VisualElement, string> HtmlVisualElementToTag = new Dictionary<VisualElement, string>();

        // Store elements with explicitly set flexDirection
        public HashSet<VisualElement> ElementsWithExplicitFlexDirection = new HashSet<VisualElement>();

        // Store media queries and their styles
        public List<MediaQuery> mediaQueries = new List<MediaQuery>();

        // Store original styles for elements to restore when media queries no longer match
        public Dictionary<VisualElement, Dictionary<string, object>> originalStyles = new Dictionary<VisualElement, Dictionary<string, object>>();

        // Store hover styles for elements
        public Dictionary<string, Dictionary<string, string>> hoverStylesMap = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        // Store original styles for elements to restore after hover
        public Dictionary<VisualElement, Dictionary<string, object>> originalHoverStyles = new Dictionary<VisualElement, Dictionary<string, object>>();

        // Store script content from <script> tags
        public StringBuilder scriptContent = new StringBuilder();
    }

    /// <summary>
    /// Media query class to store media condition and styles
    /// </summary>
    private class MediaQuery
    {
        public string condition;
        public Dictionary<string, Dictionary<string, string>> styles;
        public float maxWidth;

        public MediaQuery(string condition, Dictionary<string, Dictionary<string, string>> styles)
        {
            this.condition = condition;
            this.styles = styles;
            this.maxWidth = ParseMaxWidth(condition);
        }

        private float ParseMaxWidth(string condition)
        {
            // Simple parsing for max-width media queries
            if (condition.Contains("max-width"))
            {
                string[] parts = condition.Split(' ');
                foreach (string part in parts)
                {
                    if (part.Contains("px"))
                    {
                        string value = part.Replace("px", "").Replace(")", "").Replace(",", "");
                        if (float.TryParse(value, out float width))
                        {
                            return width;
                        }
                    }
                }
            }
            return float.MaxValue;
        }

        public bool Matches(float width)
        {
            return width <= maxWidth;
        }
    }

    /// <summary>
    /// Parse CSS color string to Unity Color
    /// </summary>
    /// <param name="colorString">CSS color string (e.g., "#FF0000", "#333", "red", "rgb(255,0,0)")</param>
    /// <returns>Unity Color</returns>
    private static Color ParseColor(string colorString)
    {
        // Simplified color parsing
        colorString = colorString.Trim();
        
        // Handle hex colors
        if (colorString.StartsWith("#"))
        {
            string hex = colorString.Substring(1);
            if (hex.Length == 6)
            {
                var r = byte.Parse(hex.Substring(0, 2), System.Globalization.NumberStyles.HexNumber);
                var g = byte.Parse(hex.Substring(2, 2), System.Globalization.NumberStyles.HexNumber);
                var b = byte.Parse(hex.Substring(4, 2), System.Globalization.NumberStyles.HexNumber);
                var col = new Color32(r, g, b, 255);
                return col;
            }
            else if (hex.Length == 3)
            {
                // Handle 3-digit hex colors (e.g., #333 -> #333333)
                var r = byte.Parse(hex.Substring(0, 1) + hex.Substring(0, 1), System.Globalization.NumberStyles.HexNumber);
                var g = byte.Parse(hex.Substring(1, 1) + hex.Substring(1, 1), System.Globalization.NumberStyles.HexNumber);
                var b = byte.Parse(hex.Substring(2, 1) + hex.Substring(2, 1), System.Globalization.NumberStyles.HexNumber);
                var col = new Color32(r, g, b, 255);
                return col;
            }
        }
        
        // Handle named colors (simplified)
        switch (colorString.ToLowerInvariant())
        {
            case "red": return Color.red;
            case "green": return Color.green;
            case "blue": return Color.blue;
            case "white": return Color.white;
            case "black": return Color.black;
            case "yellow": return Color.yellow;
            case "cyan": return Color.cyan;
            case "magenta": return Color.magenta;
        }
        
        // Default to white if parsing fails
        return Color.white;
    }

    /// <summary>
    /// Parse CSS length string to Unity UI Toolkit Length
    /// </summary>
    /// <param name="lengthString">CSS length string (e.g., "100px", "50%", "100", "calc(100vh - 80px)", "clamp(2rem, 5vw, 4rem)")</param>
    /// <returns>Unity UI Toolkit Length</returns>
    private static Length ParseLength(string lengthString)
    {
        try
        {
            string trimmedValue = lengthString.Trim();
            
            // Handle calc() expressions
            if (trimmedValue.StartsWith("calc(") && trimmedValue.EndsWith(")"))
            {
                string calcExpression = trimmedValue.Substring(5, trimmedValue.Length - 6).Trim();
                float calculatedValue = EvaluateCalcExpression(calcExpression);
                return calculatedValue;
            }
            // Handle clamp() expressions
            else if (trimmedValue.StartsWith("clamp(") && trimmedValue.EndsWith(")"))
            {
                string clampExpression = trimmedValue.Substring(6, trimmedValue.Length - 7).Trim();
                float clampedValue = EvaluateClampExpression(clampExpression);
                return clampedValue;
            }
            else if (trimmedValue.StartsWith("auto"))
            {
                return Length.Auto();
            }
            else if (trimmedValue.EndsWith("%"))
            {
                float percent = float.Parse(trimmedValue.Replace("%", ""));
                return Length.Percent(percent);
            }
            else if (trimmedValue.EndsWith("px"))
            {
                float pixels = float.Parse(trimmedValue.Replace("px", ""));
                return pixels;
            }
            else if (trimmedValue.EndsWith("vh"))
            {
                float percent = float.Parse(trimmedValue.Replace("vh", ""));
                var pixels = percent * Screen.height / 100;
                return pixels;
            }
            else if (trimmedValue.EndsWith("vw"))
            {
                float percent = float.Parse(trimmedValue.Replace("vw", ""));
                var pixels = percent * Screen.width / 100;
                return pixels;
            }
            else if (trimmedValue.EndsWith("rem"))
            {
                float remValue = float.Parse(trimmedValue.Replace("rem", ""));
                var pixels = remValue * 16; // Assume 1rem = 16px
                return pixels;
            }
            else if (float.TryParse(trimmedValue, out float value))
            {
                // Assume pixels if no unit specified
                return value;
            }
        }
        catch {}
        
        // Default to 0 pixels if parsing fails
        return 0;
    }
    
    /// <summary>
    /// Evaluate a calc() expression and return the result in pixels
    /// </summary>
    /// <param name="expression">The calc expression without the calc() wrapper</param>
    /// <returns>The calculated value in pixels</returns>
    private static float EvaluateCalcExpression(string expression)
    {
        // Remove all whitespace for easier parsing
        string normalizedExpression = expression.Replace(" ", "");
        
        // Simple expression evaluation for basic operators (+, -, *, /)
        // This is a simplified implementation that handles linear expressions
        // For more complex expressions, a proper parser would be needed
        
        // Split expression into tokens
        List<object> tokens = new List<object>();
        int i = 0;
        while (i < normalizedExpression.Length)
        {
            char c = normalizedExpression[i];
            
            if (char.IsDigit(c) || c == '.')
            {
                // Parse number
                int start = i;
                while (i < normalizedExpression.Length && (char.IsDigit(normalizedExpression[i]) || normalizedExpression[i] == '.'))
                {
                    i++;
                }
                string numberStr = normalizedExpression.Substring(start, i - start);
                float number = float.Parse(numberStr);
                
                // Parse unit if present
                if (i < normalizedExpression.Length && !IsOperator(normalizedExpression[i]))
                {
                    int unitStart = i;
                    while (i < normalizedExpression.Length && !IsOperator(normalizedExpression[i]))
                    {
                        i++;
                    }
                    string unit = normalizedExpression.Substring(unitStart, i - unitStart);
                    float pixels = ConvertToPixels(number, unit);
                    tokens.Add(pixels);
                }
                else
                {
                    tokens.Add(number);
                }
            }
            else if (IsOperator(c))
            {
                tokens.Add(c);
                i++;
            }
            else
            {
                // Handle other characters (e.g., variables)
                // For now, we'll skip them and return 0
                i++;
            }
        }
        
        // Evaluate the tokenized expression
        if (tokens.Count == 0)
        {
            return 0;
        }
        
        float result = Convert.ToSingle(tokens[0]);
        for (int j = 1; j < tokens.Count; j += 2)
        {
            if (j + 1 >= tokens.Count)
            {
                break;
            }
            
            char op = (char)tokens[j];
            float value = Convert.ToSingle(tokens[j + 1]);
            
            switch (op)
            {
                case '+':
                    result += value;
                    break;
                case '-':
                    result -= value;
                    break;
                case '*':
                    result *= value;
                    break;
                case '/':
                    if (value != 0)
                    {
                        result /= value;
                    }
                    break;
            }
        }
        
        return result;
    }
    
    /// <summary>
    /// Check if a character is an arithmetic operator
    /// </summary>
    /// <param name="c">The character to check</param>
    /// <returns>True if the character is an operator</returns>
    private static bool IsOperator(char c)
    {
        return c == '+' || c == '-' || c == '*' || c == '/';
    }
    
    /// <summary>
    /// Evaluate a clamp() expression and return the result in pixels
    /// </summary>
    /// <param name="expression">The clamp expression without the clamp() wrapper</param>
    /// <returns>The calculated value in pixels, clamped between min and max</returns>
    private static float EvaluateClampExpression(string expression)
    {
        // Split the expression into min, preferred, and max values
        string[] parts = expression.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3)
        {
            return 0;
        }
        
        // Parse each value
        string minValueStr = parts[0].Trim();
        string preferredValueStr = parts[1].Trim();
        string maxValueStr = parts[2].Trim();
        
        // Convert each value to pixels
        float minValue = ConvertToPixelsFromLength(minValueStr);
        float preferredValue = ConvertToPixelsFromLength(preferredValueStr);
        float maxValue = ConvertToPixelsFromLength(maxValueStr);
        
        // Clamp the preferred value between min and max
        float clampedValue = Mathf.Clamp(preferredValue, minValue, maxValue);
        
        return clampedValue;
    }
    
    /// <summary>
    /// Convert a length string to pixels
    /// </summary>
    /// <param name="lengthString">CSS length string (e.g., "2rem", "5vw", "4rem")</param>
    /// <returns>The value in pixels</returns>
    private static float ConvertToPixelsFromLength(string lengthString)
    {
        string trimmedValue = lengthString.Trim();
        
        // Handle calc() expressions inside clamp()
        if (trimmedValue.StartsWith("calc(") && trimmedValue.EndsWith(")"))
        {
            string calcExpression = trimmedValue.Substring(5, trimmedValue.Length - 6).Trim();
            return EvaluateCalcExpression(calcExpression);
        }
        
        // Handle percentage values
        if (trimmedValue.EndsWith("%"))
        {
            float percent = float.Parse(trimmedValue.Replace("%", ""));
            // For clamp(), assume % is relative to viewport width
            return percent * Screen.width / 100;
        }
        
        // Handle other units
        if (trimmedValue.EndsWith("px"))
        {
            return float.Parse(trimmedValue.Replace("px", ""));
        }
        else if (trimmedValue.EndsWith("vh"))
        {
            float percent = float.Parse(trimmedValue.Replace("vh", ""));
            return percent * Screen.height / 100;
        }
        else if (trimmedValue.EndsWith("vw"))
        {
            float percent = float.Parse(trimmedValue.Replace("vw", ""));
            return percent * Screen.width / 100;
        }
        else if (trimmedValue.EndsWith("rem"))
        {
            float remValue = float.Parse(trimmedValue.Replace("rem", ""));
            return remValue * 16; // Assume 1rem = 16px
        }
        else if (float.TryParse(trimmedValue, out float value))
        {
            // Assume pixels if no unit specified
            return value;
        }
        
        return 0;
    }
    
    /// <summary>
    /// Convert a value with unit to pixels
    /// </summary>
    /// <param name="value">The numeric value</param>
    /// <param name="unit">The unit (px, vh, vw, rem, etc.)</param>
    /// <returns>The value converted to pixels</returns>
    private static float ConvertToPixels(float value, string unit)
    {
        switch (unit)
        {
            case "px":
                return value;
            case "vh":
                return value * Screen.height / 100;
            case "vw":
                return value * Screen.width / 100;
            case "rem":
                return value * 16; // Assume 1rem = 16px
            case "%":
                // For calc(), we'll assume % is relative to parent's dimension
                // This is a simplification, as actual behavior depends on context
                return value; // Return as-is for now
            default:
                return value;
        }
    }
    
 
    
    /// <summary>
    /// Adjust parent's flex direction based on child node types
    /// </summary>
    /// <param name="parentVE">Parent VisualElement to adjust</param>
    private static void AdjustParentFlexDirectionBasedOnChildren(VisualElement parentVE, ConvertedVisualTree convertedTree)
    {
        // Skip if parent has no children
        if (parentVE.childCount <= 1)
            return;

        // Skip if flexDirection is already explicitly set
        if (convertedTree.ElementsWithExplicitFlexDirection.Contains(parentVE))
            return;

        // Check if parent is a div or other generic container
        string parentTagName = string.Empty;
        if (convertedTree.HtmlVisualElementToTag.ContainsKey(parentVE))
        {
            parentTagName = convertedTree.HtmlVisualElementToTag[parentVE];
        }
        
        // List of inline-like tags that should be arranged horizontally
        List<string> inlineLikeTags = new List<string> {
            "span", "a", "button", "img", "label", "textarea",
            "i", "b", "em", "strong", "code", "sup", "sub", "small"
        };
        
        // List of block-like tags that should be arranged vertically
        List<string> blockLikeTags = new List<string> {
            "div", "p", "h1", "h2", "h3", "h4", "h5", "h6",
            "section", "article", "header", "footer", "nav", "main",
            "ul", "ol", "li", "form", "table","input","select"
        };
        
        // Count inline-like and block-like children
        int inlineLikeCount = 0;
        int blockLikeCount = 0;
        
        foreach (var child in parentVE.Children())
        {
            string childTagName = string.Empty;
            if (convertedTree.HtmlVisualElementToTag.ContainsKey(child))
            {
                childTagName = convertedTree.HtmlVisualElementToTag[child];
            }
            
            if (inlineLikeTags.Contains(childTagName.ToLower()))
            {
                inlineLikeCount++;
            }
            else if (blockLikeTags.Contains(childTagName.ToLower()))
            {
                blockLikeCount++;
            }
        }
        
        // Determine flex direction based on child types
        // If parent is a div and has inline-like children, use horizontal layout
        if (blockLikeCount>0)
        {
            parentVE.style.flexDirection = FlexDirection.Column;
        }
        // For other cases, default to horizontal layout
        else
        {
            parentVE.style.flexDirection = FlexDirection.Row;
        }
    }

    /// <summary>
    /// Resolve CSS variables in a value string
    /// </summary>
    /// <param name="value">CSS value string potentially containing variables (e.g., "var(--primary-color)")</param>
    /// <param name="cssVariables">Dictionary of CSS variables</param>
    /// <returns>Resolved value with variables replaced</returns>
    private static string ResolveCssVariables(string value, Dictionary<string, string> cssVariables)
    {
        if (string.IsNullOrEmpty(value)) return value;
        
        // Check if value contains CSS variable
        if (value.Contains("var(--"))
        {
            // Extract variable name
            int startIndex = value.IndexOf("var(--") + 4;
            int endIndex = value.IndexOf(")", startIndex);
            if (endIndex > startIndex)
            {
                string varName = value.Substring(startIndex, endIndex - startIndex).Trim();
                
                // Resolve variable
                if (cssVariables.TryGetValue(varName, out string varValue))
                {
                    // Recursively resolve nested variables
                    varValue = ResolveCssVariables(varValue, cssVariables);
                    // Replace variable reference with value
                    return value.Replace($"var({varName})", varValue);
                }
                else
                {
                    // Variable not found, return original value
                    return value;
                }
            }
        }
        
        return value;
    }

    /// <summary>
    /// Apply CSS property to VisualElement style using switch case for compile-time safety
    /// </summary>
    /// <param name="ve">VisualElement to apply style to</param>
    /// <param name="cssProperty">CSS property name</param>
    /// <param name="value">Property value</param>
    /// <param name="cssVariables">Dictionary of CSS variables</param>
    private static void ApplyStyleProperty(VisualElement ve, string cssProperty, string value, Dictionary<string, string> cssVariables, ConvertedVisualTree convertedTree)
    {
        // Resolve CSS variables in value
        string resolvedValue = ResolveCssVariables(value, cssVariables);
        
        switch (cssProperty.ToLowerInvariant())
        {
            // Box model properties
            case "width":
                try {
                    ve.style.width = ParseLength(resolvedValue);
                }
                catch { }
                break;
            case "height":
                try {
                    ve.style.height = ParseLength(resolvedValue);
                }
                catch { }
                break;
            case "min-width":
                try {
                    ve.style.minWidth = ParseLength(resolvedValue);
                } catch {}
                break;
            case "max-width":
                try {
                    ve.style.maxWidth = ParseLength(resolvedValue);
                } catch {}
                break;
            case "min-height":
                try {
                    ve.style.minHeight = ParseLength(resolvedValue);
                } catch {}
                break;
            case "max-height":
                try {
                    ve.style.maxHeight = ParseLength(resolvedValue);
                } catch {}
                break;
            case "margin":
                try {
                    var values = resolvedValue.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (values.Length == 1)
                    {
                        // 1 value: all directions
                        if (values[0].Equals("auto", StringComparison.OrdinalIgnoreCase))
                        {
                            // Auto margin for all directions, center horizontally and vertically
                            ve.style.marginLeft = Length.Auto();
                            ve.style.marginRight = Length.Auto();
                            ve.style.marginTop = Length.Auto();
                            ve.style.marginBottom = Length.Auto();
                        }
                        else
                        {
                            StyleLength marginValue = ParseLength(values[0]);
                            ve.style.marginLeft = marginValue;
                            ve.style.marginRight = marginValue;
                            ve.style.marginTop = marginValue;
                            ve.style.marginBottom = marginValue;
                        }
                    }
                    else if (values.Length == 2)
                    {
                        // 2 values: top/bottom, left/right
                        if (values[0].Equals("auto", StringComparison.OrdinalIgnoreCase) && values[1].Equals("auto", StringComparison.OrdinalIgnoreCase))
                        {
                            // Auto margin for both vertical and horizontal, center completely
                            ve.style.marginLeft = Length.Auto();
                            ve.style.marginRight = Length.Auto();
                            ve.style.marginTop = Length.Auto();
                            ve.style.marginBottom = Length.Auto();
                        }
                        else if (values[1].Equals("auto", StringComparison.OrdinalIgnoreCase))
                        {
                            // Auto margin for horizontal, center horizontally
                            StyleLength verticalMargin = ParseLength(values[0]);
                            ve.style.marginTop = verticalMargin;
                            ve.style.marginBottom = verticalMargin;
                            ve.style.marginLeft = Length.Auto();
                            ve.style.marginRight = Length.Auto();
                        }
                        else if (values[0].Equals("auto", StringComparison.OrdinalIgnoreCase))
                        {
                            // Auto margin for vertical, center vertically
                            StyleLength horizontalMargin = ParseLength(values[1]);
                            ve.style.marginLeft = horizontalMargin;
                            ve.style.marginRight = horizontalMargin;
                            ve.style.marginTop = Length.Auto();
                            ve.style.marginBottom = Length.Auto();
                        }
                        else
                        {
                            StyleLength verticalMargin = ParseLength(values[0]);
                            StyleLength horizontalMargin = ParseLength(values[1]);
                            ve.style.marginTop = verticalMargin;
                            ve.style.marginBottom = verticalMargin;
                            ve.style.marginLeft = horizontalMargin;
                            ve.style.marginRight = horizontalMargin;
                        }
                    }
                    else if (values.Length == 3)
                    {
                        // 3 values: top, left/right, bottom
                        bool topAuto = values[0].Equals("auto", StringComparison.OrdinalIgnoreCase);
                        bool horizontalAuto = values[1].Equals("auto", StringComparison.OrdinalIgnoreCase);
                        bool bottomAuto = values[2].Equals("auto", StringComparison.OrdinalIgnoreCase);

                        if (horizontalAuto)
                        {
                            // Auto margin for horizontal, center horizontally
                            if (topAuto || bottomAuto)
                            {
                                // If any vertical is auto, also center vertically
                                ve.style.marginTop = Length.Auto();
                                ve.style.marginBottom = Length.Auto();
                                ve.style.marginLeft = Length.Auto();
                                ve.style.marginRight = Length.Auto();
                            }
                            else
                            {
                                StyleLength topMargin = ParseLength(values[0]);
                                StyleLength bottomMargin = ParseLength(values[2]);
                                ve.style.marginTop = topMargin;
                                ve.style.marginBottom = bottomMargin;
                                ve.style.marginLeft = Length.Auto();
                                ve.style.marginRight = Length.Auto();
                            }
                        }
                        else
                        {
                            // No auto margin, use regular parsing
                            StyleLength topMargin = ParseLength(values[0]);
                            StyleLength horizontalMargin = ParseLength(values[1]);
                            StyleLength bottomMargin = ParseLength(values[2]);
                            ve.style.marginTop = topMargin;
                            ve.style.marginLeft = horizontalMargin;
                            ve.style.marginRight = horizontalMargin;
                            ve.style.marginBottom = bottomMargin;
                        }
                    }
                    else if (values.Length == 4)
                    {
                        // 4 values: top, right, bottom, left (clockwise)
                        bool topAuto = values[0].Equals("auto", StringComparison.OrdinalIgnoreCase);
                        bool rightAuto = values[1].Equals("auto", StringComparison.OrdinalIgnoreCase);
                        bool bottomAuto = values[2].Equals("auto", StringComparison.OrdinalIgnoreCase);
                        bool leftAuto = values[3].Equals("auto", StringComparison.OrdinalIgnoreCase);

                        ve.style.marginRight = rightAuto ? Length.Auto() : ParseLength(values[1]);
                        ve.style.marginLeft = leftAuto ? Length.Auto() : ParseLength(values[3]);
                        ve.style.marginTop = topAuto ? Length.Auto() : ParseLength(values[0]);
                        ve.style.marginBottom = bottomAuto ? Length.Auto() : ParseLength(values[2]);
                    }
                } catch {}
                break;
            case "margin-left":
                try {
                    if (resolvedValue.Equals("auto", StringComparison.OrdinalIgnoreCase))
                    {
                        // Auto margin for left, check if right is also auto
                        // For simplicity, set both to 0 and use alignSelf to center
                        ve.style.marginLeft = Length.Auto();
                    }
                    else
                    {
                        ve.style.marginLeft = ParseLength(resolvedValue);
                    }
                } catch {}
                break;
            case "margin-right":
                try {
                    if (resolvedValue.Equals("auto", StringComparison.OrdinalIgnoreCase))
                    {
                        // Auto margin for right, check if left is also auto
                        // For simplicity, set both to 0 and use alignSelf to center
                        ve.style.marginRight = Length.Auto();
                    }
                    else
                    {
                        ve.style.marginRight = ParseLength(resolvedValue);
                    }
                } catch {}
                break;
            case "margin-top":
                try {
                    if (resolvedValue.Equals("auto", StringComparison.OrdinalIgnoreCase))
                    {
                        // Auto margin for top, check if bottom is also auto
                        // For simplicity, set both to 0 and use alignSelf to center
                        ve.style.marginTop = Length.Auto();
                    }
                    else
                    {
                        ve.style.marginTop = ParseLength(resolvedValue);
                    }
                } catch {}
                break;
            case "margin-bottom":
                try {
                    if (resolvedValue.Equals("auto", StringComparison.OrdinalIgnoreCase))
                    {
                        // Auto margin for bottom, check if top is also auto
                        // For simplicity, set both to 0 and use alignSelf to center
                        ve.style.marginBottom = Length.Auto();
                    }
                    else
                    {
                        ve.style.marginBottom = ParseLength(resolvedValue);
                    }
                } catch {}
                break;
            case "padding":
                try {
                    var values = resolvedValue.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (values.Length == 1)
                    {
                        // 1 value: all directions
                        StyleLength paddingValue = ParseLength(values[0]);
                        ve.style.paddingLeft = paddingValue;
                        ve.style.paddingRight = paddingValue;
                        ve.style.paddingTop = paddingValue;
                        ve.style.paddingBottom = paddingValue;
                    }
                    else if (values.Length == 2)
                    {
                        // 2 values: top/bottom, left/right
                        StyleLength verticalPadding = ParseLength(values[0]);
                        StyleLength horizontalPadding = ParseLength(values[1]);
                        ve.style.paddingTop = verticalPadding;
                        ve.style.paddingBottom = verticalPadding;
                        ve.style.paddingLeft = horizontalPadding;
                        ve.style.paddingRight = horizontalPadding;
                    }
                    else if (values.Length == 3)
                    {
                        // 3 values: top, left/right, bottom
                        StyleLength topPadding = ParseLength(values[0]);
                        StyleLength horizontalPadding = ParseLength(values[1]);
                        StyleLength bottomPadding = ParseLength(values[2]);
                        ve.style.paddingTop = topPadding;
                        ve.style.paddingLeft = horizontalPadding;
                        ve.style.paddingRight = horizontalPadding;
                        ve.style.paddingBottom = bottomPadding;
                    }
                    else if (values.Length == 4)
                    {
                        // 4 values: top, right, bottom, left (clockwise)
                        ve.style.paddingTop = ParseLength(values[0]);
                        ve.style.paddingRight = ParseLength(values[1]);
                        ve.style.paddingBottom = ParseLength(values[2]);
                        ve.style.paddingLeft = ParseLength(values[3]);
                    }
                } catch {}
                break;
            case "padding-left":
                try {
                    ve.style.paddingLeft = ParseLength(resolvedValue);;
                } catch {}
                break;
            case "padding-right":
                try {
                    ve.style.paddingRight = ParseLength(resolvedValue);;
                } catch {}
                break;
            case "padding-top":
                try {
                    ve.style.paddingTop = ParseLength(resolvedValue);;
                } catch {}
                break;
            case "padding-bottom":
                try {
                    ve.style.paddingBottom = ParseLength(resolvedValue);;
                } catch {}
                break;
            case "border-radius":
                try {
                        StyleLength radius = ParseLength(resolvedValue);
                        ve.style.borderTopLeftRadius = radius;
                        ve.style.borderTopRightRadius = radius;
                        ve.style.borderBottomLeftRadius = radius;
                        ve.style.borderBottomRightRadius = radius;
                } catch {}
                break;
            case "box-shadow":
                try {
                    // Handle box-shadow property
                    // Format: box-shadow: 0 12px 24px rgba(0, 0, 0, 0.12);
                    string[] parts = resolvedValue.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 4)
                    {
                        // Extract shadow values
                        float offsetX = float.Parse(parts[0].Replace("px", ""));
                        float offsetY = float.Parse(parts[1].Replace("px", ""));
                        float blurRadius = float.Parse(parts[2].Replace("px", ""));
                        
                        // Extract color
                        string colorPart = parts[3];
                        if (colorPart.StartsWith("rgba"))
                        {
                            // Parse rgba color
                            int startIndex = colorPart.IndexOf("(") + 1;
                            int endIndex = colorPart.IndexOf(")");
                            string rgbaValues = colorPart.Substring(startIndex, endIndex - startIndex);
                            string[] rgbaParts = rgbaValues.Split(',');
                            if (rgbaParts.Length == 4)
                            {
                                float r = float.Parse(rgbaParts[0].Trim()) / 255f;
                                float g = float.Parse(rgbaParts[1].Trim()) / 255f;
                                float b = float.Parse(rgbaParts[2].Trim()) / 255f;
                                float a = float.Parse(rgbaParts[3].Trim());
                                Color shadowColor = new Color(r, g, b, a);
                                
                                // Apply shadow
                                //ve.style.unityShadowColor = shadowColor;
                                //ve.style.unityShadowOffset = new Vector2(offsetX, offsetY);
                                //ve.style.unityShadowBlurRadius = blurRadius;
                                //ve.style.unityShadowSpread = 0;
                            }
                        }
                    }
                } catch {}
                break;
            
            // Positioning properties
            case "position":
                switch (resolvedValue.ToLowerInvariant())
                {
                    case "absolute":
                        ve.style.position = Position.Absolute;
                        break;
                    case "relative":
                        ve.style.position = Position.Relative;
                        break;
                    case "fixed":
                    case "sticky":
                        //ve.style.position = Position.Absolute;
                        // For fixed and sticky positioning, ensure element stays at top
                        ve.style.top = 0;
                        ve.style.left = 0;
                        ve.style.width = Length.Percent(100);
                        // Unity UI Toolkit doesn't have zIndex property
                        // We'll use bringToFront() instead
                        //ve.BringToFront();
                        break;
                    default:
                        ve.style.position = Position.Relative;
                        break;
                }
                break;
            case "top":
                try {
                    ve.style.top = ParseLength(resolvedValue);
                } catch {}
                break;
            case "right":
                try {
                    ve.style.right = ParseLength(resolvedValue);
                } catch {}
                break;
            case "bottom":
                try {
                    ve.style.bottom = ParseLength(resolvedValue);
                } catch {}
                break;
            case "left":
                try {
                    ve.style.left = ParseLength(resolvedValue);
                } catch {}
                break;
            case "z-index":
                // Unity UI Toolkit doesn't have zIndex property
                break;
            
            // Flexbox properties
            case "display":
                switch (resolvedValue.ToLowerInvariant())
                {
                    case "none":
                        ve.style.display = DisplayStyle.None;
                        break;
                    case "flex":
                        ve.style.display = DisplayStyle.Flex;
                        ve.style.flexDirection = FlexDirection.Row;
                        convertedTree.ElementsWithExplicitFlexDirection.Add(ve);
                        break;
                    case "inline-flex":
                        ve.style.display = DisplayStyle.Flex;
                        ve.style.flexDirection = FlexDirection.Row;
                        convertedTree.ElementsWithExplicitFlexDirection.Add(ve);
                        break;
                    case "grid":
                        ve.style.display = DisplayStyle.Flex;
                        ve.style.flexDirection = FlexDirection.Row;
                        convertedTree.ElementsWithExplicitFlexDirection.Add(ve);
                        break;
                    case "block":
                        ve.style.display = DisplayStyle.Flex;
                        // Block elements should take full width
                        ve.style.width = Length.Percent(100);
                        break;
                    case "inline":
                        ve.style.display = DisplayStyle.Flex;
                        // Inline elements should not take full width
                        ve.style.width = Length.Auto();
                        ve.style.flexShrink = 1;
                        break;
                    case "inline-block":
                        ve.style.display = DisplayStyle.Flex;
                        // Inline-block elements should not take full width but can have set dimensions
                        ve.style.width = Length.Auto();
                        break;
                    case "list-item":
                        ve.style.display = DisplayStyle.Flex;
                        // For list items, we'll add some left padding to simulate list indentation
                        ve.style.paddingLeft = 20;
                        break;
                    case "table":
                        ve.style.display = DisplayStyle.Flex;
                        ve.style.flexDirection = FlexDirection.Row;
                        convertedTree.ElementsWithExplicitFlexDirection.Add(ve);
                        break;
                    case "table-row":
                        ve.style.display = DisplayStyle.Flex;
                        ve.style.flexDirection = FlexDirection.Row;
                        convertedTree.ElementsWithExplicitFlexDirection.Add(ve);
                        break;
                    case "table-cell":
                        ve.style.display = DisplayStyle.Flex;
                        ve.style.flexDirection = FlexDirection.Row;
                        convertedTree.ElementsWithExplicitFlexDirection.Add(ve);
                        ve.style.flexGrow = 1;
                        break;
                    default:
                        ve.style.display = DisplayStyle.Flex;
                        break;
                }
                break;
            case "grid-template-columns":
                // Unity UI Toolkit doesn't have Grid, use Flex as fallback
                // Handle grid-template-columns patterns
                ve.style.flexDirection = FlexDirection.Row;
                ve.style.justifyContent = Justify.SpaceBetween;
                convertedTree.ElementsWithExplicitFlexDirection.Add(ve);
                // Parse grid-template-columns value
                string gridValue = resolvedValue.Trim();
                if (gridValue.Contains("repeat(auto-fit, minmax"))
                {
                    // Extract minmax values
                    try
                    {
                        int startIndex = gridValue.IndexOf("minmax(") + 7;
                        int endIndex = gridValue.IndexOf(")", startIndex);
                        string minmaxValue = gridValue.Substring(startIndex, endIndex - startIndex);
                        string[] minmaxParts = minmaxValue.Split(',');
                        if (minmaxParts.Length == 2)
                        {
                            string minValue = minmaxParts[0].Trim();
                            // Store min width for child elements
                            ve.userData = new Tuple<string, string>("grid-template-columns", minValue);
                        }
                    }
                    catch {}
                }
                break;
            case "flex":
                try {
                    ve.style.flexGrow = float.Parse(resolvedValue);
                } catch {}
                break;
            case "flex-basis":
                try
                {
                    ve.style.flexBasis = float.Parse(resolvedValue);
                }
                catch { }
                break;
            case "flex-grow":
                try {
                    ve.style.flexGrow = float.Parse(resolvedValue);
                } catch {}
                break;
            case "flex-wrap":
                switch (resolvedValue.ToLowerInvariant())
                {
                    case "nowrap":
                        ve.style.flexWrap = Wrap.NoWrap;
                        break;
                    case "wrap":
                        ve.style.flexWrap = Wrap.Wrap;
                        break;
                    case "wrap-reverse":
                        ve.style.flexWrap = Wrap.WrapReverse;
                        break;
                    default:
                        ve.style.flexWrap = Wrap.NoWrap;
                        break;
                }
                break;
            case "flex-direction":
                switch (resolvedValue.ToLowerInvariant())
                {
                    case "row":
                        ve.style.flexDirection = FlexDirection.Row;
                        break;
                    case "row-reverse":
                        ve.style.flexDirection = FlexDirection.RowReverse;
                        break;
                    case "column":
                        ve.style.flexDirection = FlexDirection.Column;
                        break;
                    case "column-reverse":
                        ve.style.flexDirection = FlexDirection.ColumnReverse;
                        break;
                    default:
                        ve.style.flexDirection = FlexDirection.Row;
                        break;
                }
                convertedTree.ElementsWithExplicitFlexDirection.Add(ve);
                break;
            case "gap":
                try {
                    StyleLength gapValue = ParseLength(resolvedValue);
                    // Store gap value in userData for later use when adding child elements
                    ve.userData = new Tuple<StyleLength, string>(gapValue, "gap");
                } catch {}
                break;
            case "align-items":
                switch (resolvedValue.ToLowerInvariant())
                {
                    case "center":
                        ve.style.alignItems = Align.Center;
                        break;
                    case "flex-start":
                        ve.style.alignItems = Align.FlexStart;
                        break;
                    case "flex-end":
                        ve.style.alignItems = Align.FlexEnd;
                        break;
                    case "stretch":
                        ve.style.alignItems = Align.Stretch;
                        break;
                }
                break;
            case "align-self":
                switch (resolvedValue.ToLowerInvariant())
                {
                    case "center":
                        ve.style.alignSelf = Align.Center;
                        break;
                    case "flex-start":
                        ve.style.alignSelf = Align.FlexStart;
                        break;
                    case "flex-end":
                        ve.style.alignSelf = Align.FlexEnd;
                        break;
                    case "stretch":
                        ve.style.alignSelf = Align.Stretch;
                        break;
                }
                break;
            case "justify-content":
                switch (resolvedValue.ToLowerInvariant())
                {
                    case "flex-end":
                        ve.style.justifyContent = Justify.FlexEnd;
                        break;
                    case "center":
                        ve.style.justifyContent = Justify.Center;
                        break;
                    case "space-between":
                        ve.style.justifyContent = Justify.SpaceBetween;
                        break;
                    case "space-around":
                        ve.style.justifyContent = Justify.SpaceAround;
                        break;
                    case "flex-start":
                        ve.style.justifyContent = Justify.FlexStart;
                        break;
                }
                break;
            case "justify-self":
                // Unity UI Toolkit doesn't have justifySelf property
                break;
            
            // Typography properties
            case "font-size":
                try {
                    if (resolvedValue == "inherit" || resolvedValue == "initial")
                    {
                        // Handle inheritance (simplified)
                    } else{
                        ve.style.fontSize = ParseLength(resolvedValue);
                    }
                } catch {}
                break;
            case "font-weight":
                try {
                    if (resolvedValue.ToLowerInvariant().Contains("bold") || resolvedValue == "600" || resolvedValue == "700")
                        ve.style.unityFontStyleAndWeight = FontStyle.Bold;
                    else
                        ve.style.unityFontStyleAndWeight = FontStyle.Normal;
                } catch {}
                break;
            case "font-family":
                // Unity UI Toolkit uses font property
                break;
            case "color":
                ve.style.color = ParseColor(resolvedValue);
                break;
            case "text-align":
                switch (resolvedValue.ToLowerInvariant())
                {
                    case "left":
                        ve.style.unityTextAlign = TextAnchor.UpperLeft;
                        break;
                    case "center":
                        ve.style.unityTextAlign = TextAnchor.UpperCenter;
                        break;
                    case "right":
                        ve.style.unityTextAlign = TextAnchor.UpperRight;
                        break;
                }
                break;
            case "text-decoration":
                // Unity UI Toolkit doesn't have direct text-decoration property
                break;
            case "line-height":
                // Unity UI Toolkit doesn't have lineHeight property
                break;
            case "white-space":
                if (resolvedValue == "nowrap")
                    ve.style.whiteSpace = WhiteSpace.NoWrap;
                else
                    ve.style.whiteSpace = WhiteSpace.Normal;
                break;
            case "vertical-align":
                if (resolvedValue == "middle")
                    ve.style.alignSelf = Align.Center;
                else if (resolvedValue == "top")
                    ve.style.alignSelf = Align.FlexStart;
                else if (resolvedValue == "bottom")
                    ve.style.alignSelf = Align.FlexEnd;
                break;
            case "text-transform":
                if (ve is Label label)
                {
                    switch (resolvedValue.ToLowerInvariant())
                    {
                        case "uppercase":
                            label.text = label.text.ToUpperInvariant();
                            break;
                        case "lowercase":
                            label.text = label.text.ToLowerInvariant();
                            break;
                        case "capitalize":
                            // Simple capitalize implementation
                            if (!string.IsNullOrEmpty(label.text))
                            {
                                char[] chars = label.text.ToLowerInvariant().ToCharArray();
                                bool newWord = true;
                                for (int i = 0; i < chars.Length; i++)
                                {
                                    if (char.IsWhiteSpace(chars[i]))
                                    {
                                        newWord = true;
                                    }
                                    else if (newWord)
                                    {
                                        chars[i] = char.ToUpperInvariant(chars[i]);
                                        newWord = false;
                                    }
                                }
                                label.text = new string(chars);
                            }
                            break;
                    }
                }
                break;
            case "letter-spacing":
                try {
                    float letterSpacing = float.Parse(resolvedValue.Replace("px", "").Replace("em", "").Replace("rem", ""));
                    ve.style.letterSpacing = letterSpacing;
                } catch {}
                break;
            case "animation":
                try {
                    // Handle simple animation names
                    if (resolvedValue.Contains("countUp"))
                    {
                        // Store animation info in userData for later use
                        ve.userData = new Tuple<string, float>("countUp", 2.0f);
                    }
                } catch {}
                break;
            case "transform":
                try {
                    // Handle transform property
                    string transformValue = resolvedValue.Trim();
                    
                    // Reset transform first
                    Vector3 translate = new Vector3(0, 0, 0);
                    
                    // Handle translateY
                    if (transformValue.Contains("translateY"))
                    {
                        int startIndex = transformValue.IndexOf("translateY(") + 11;
                        int endIndex = transformValue.IndexOf(")", startIndex);
                        string yValueStr = transformValue.Substring(startIndex, endIndex - startIndex).Trim();
                        
                        if (yValueStr.EndsWith("px"))
                        {
                            float yValue = float.Parse(yValueStr.Replace("px", ""));
                            translate += new Vector3(0, yValue, 0);
                        }
                    }
                    
                    // Handle translateX
                    if (transformValue.Contains("translateX"))
                    {
                        int startIndex = transformValue.IndexOf("translateX(") + 11;
                        int endIndex = transformValue.IndexOf(")", startIndex);
                        string xValueStr = transformValue.Substring(startIndex, endIndex - startIndex).Trim();
                        
                        if (xValueStr.EndsWith("px"))
                        {
                            float xValue = float.Parse(xValueStr.Replace("px", ""));
                            translate += new Vector3(xValue, 0, 0);
                        }
                    }
                    
                    // Apply the transform
                    ve.transform.position = translate;
                } catch {}
                break;
            
            // Background and border properties
            case "background-color":
                ve.style.backgroundColor = ParseColor(resolvedValue);
                break;
            case "background":
                // Handle background property
                // For simple colors, treat as background-color
                if (!resolvedValue.Contains("gradient"))
                {
                    ve.style.backgroundColor = ParseColor(resolvedValue);
                }
                else if (resolvedValue.Contains("linear-gradient"))
                {
                    // Handle linear gradients
                    // Extract gradient colors
                    try {
                        string gradientPart = resolvedValue.Substring(resolvedValue.IndexOf("linear-gradient") + 14);
                        gradientPart = gradientPart.TrimStart('(').TrimEnd(')');
                        
                        // Split gradient parts
                        string[] parts = gradientPart.Split(',');
                        
                        // Process each part to handle CSS variables
                        List<string> processedParts = new List<string>();
                        foreach (string part in parts)
                        {
                            string processedPart = ResolveCssVariables(part.Trim(), cssVariables);
                            processedParts.Add(processedPart);
                        }
                        
                        // Determine if first part is an angle
                        int colorStartIndex = 0;
                        string angle = "180deg"; // Default angle
                        
                        // Check if first part is an angle
                        string firstPart = processedParts[0];
                        if (firstPart.Contains("deg") || firstPart.Contains("rad") || firstPart.Contains("turn"))
                        {
                            angle = firstPart;
                            colorStartIndex = 1;
                        }
                        
                        // Get colors
                        List<string> colors = new List<string>();
                        for (int i = colorStartIndex; i < processedParts.Count; i++)
                        {
                            string colorPart = processedParts[i];
                            // Remove position values (like "0%", "100%")
                            string[] colorAndPosition = colorPart.Split(' ');
                            string color = colorAndPosition[0];
                            colors.Add(color);
                        }
                        
                        // Use the first color as background color
                        // Unity UI Toolkit doesn't support CSS gradients directly
                        // For a better solution, you would need to create a custom shader or use a background image
                        if (colors.Count > 0)
                        {
                            ve.style.backgroundColor = ParseColor(colors[0]);
                        }
                    } catch {}
                }
                break;
            case "border":
                // Simplified border implementation
                break;
            case "outline":
                // Unity UI Toolkit doesn't have direct outline property
                break;
            
            // Other properties
            case "box-sizing":
                // Unity UI Toolkit doesn't have box-sizing property
                break;
            case "list-style":
                // Unity UI Toolkit doesn't have list-style property
                break;
            case "overflow":
                if (resolvedValue == "hidden")
                    ve.style.overflow = Overflow.Hidden;
                break;
            case "overflow-x":
                // Unity UI Toolkit doesn't have overflowX property
                break;
            case "overflow-y":
                // Unity UI Toolkit doesn't have overflowY property
                break;
            case "float":
                break;
            case "visibility":
                if (resolvedValue == "hidden")
                    ve.style.visibility = Visibility.Hidden;
                else if (resolvedValue == "visible")
                    ve.style.visibility = Visibility.Visible;
                break;
            case "opacity":
                try {
                    ve.style.opacity = float.Parse(resolvedValue);
                } catch {}
                break;
            
            // Add more CSS property cases as needed
        }
    }

     /// <summary>
    /// Build VisualElement tree and adjust layouts after all children are added
    /// </summary>
    /// <param name="htmlContent">HTML content</param>
    /// <param name="cssContent">CSS content</param>
    /// <returns>Root VisualElement</returns>
    public static VisualElement ConvertHtmlToVisualElement(string htmlContent, string cssContent = "")
    {
        // Create a new ConvertedVisualTree instance for this conversion
        ConvertedVisualTree convertedTree = new ConvertedVisualTree();
        
        // 1. Parse HTML DOM
        HtmlDocument htmlDoc = new HtmlDocument();
        htmlDoc.LoadHtml(htmlContent);
        HtmlNode rootNode = htmlDoc.DocumentNode.SelectSingleNode("//body") ?? htmlDoc.DocumentNode;

        // 2. Extract CSS from <style> tags within HTML
        var styleNodes = htmlDoc.DocumentNode.SelectNodes("//style");
        if (styleNodes != null)
        {
            foreach (var styleNode in styleNodes)
            {
                cssContent += "\n" + styleNode.InnerText;
            }
        }

        // 3. Extract script content from <script> tags
        var scriptNodes = htmlDoc.DocumentNode.SelectNodes("//script");
        if (scriptNodes != null)
        {
            foreach (var scriptNode in scriptNodes)
            {
                convertedTree.scriptContent.AppendLine(scriptNode.InnerText);
            }
        }

        // 3. Parse CSS styles
        Dictionary<string, Dictionary<string, string>> cssStyleMap;
        Dictionary<string, Dictionary<string, string>> cssVariablesBySelector;
        ParseCss(cssContent, out cssStyleMap, out cssVariablesBySelector, convertedTree);
        
        // Create base CSS variables from :root
        Dictionary<string, string> baseCssVariables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (cssVariablesBySelector.ContainsKey(":root"))
        {
            foreach (var kvp in cssVariablesBySelector[":root"])
            {
                baseCssVariables[kvp.Key] = kvp.Value;
            }
        }

        // 3. Create ScrollView for scroll support
        ScrollView scrollView = new ScrollView();
        scrollView.name = "html-root-scroll";
        scrollView.style.height = Length.Percent(100);
        scrollView.style.width = Length.Percent(100);

        // Create content container
        VisualElement contentContainer = new VisualElement();
        contentContainer.name = "html-root";
        
        // Build visual tree in content container
        RecursivelyBuildVisualTree(rootNode, contentContainer, cssStyleMap, baseCssVariables, cssVariablesBySelector, convertedTree);
        
        // Adjust layouts after all children are added
        AdjustLayoutsRecursively(contentContainer, convertedTree);

        // Add content to scroll view
        scrollView.Add(contentContainer);

        return scrollView;
    }

    /// <summary>
    /// Convert HTML string + CSS string to UXML file
    /// </summary>
    /// <param name="htmlContent">HTML content</param>
    /// <param name="cssContent">CSS content</param>
    /// <param name="uxmlSavePath">UXML save path, e.g. "Assets/UI/Converted.uxml"</param>
    public static void ConvertHtmlToUxml(string htmlContent, string cssContent, string uxmlSavePath)
    {
        VisualElement rootVE = ConvertHtmlToVisualElement(htmlContent, cssContent);

        // Generate UXML content
        StringBuilder uxmlBuilder = new StringBuilder();
        uxmlBuilder.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
        uxmlBuilder.AppendLine("<ui:UXML xmlns:ui=\"UnityEngine.UIElements\" xmlns:uie=\"UnityEditor.UIElements\" editor-extension-mode=\"False\">");
        uxmlBuilder.AppendLine($"  <ui:VisualElement name=\"{rootVE.name}\">");
        
        GenerateUxmlFromVisualElement(rootVE, uxmlBuilder, 2);
        
        uxmlBuilder.AppendLine("  </ui:VisualElement>");
        uxmlBuilder.AppendLine("</ui:UXML>");

        // Save UXML file
        File.WriteAllText(uxmlSavePath, uxmlBuilder.ToString(), Encoding.UTF8);

        Debug.Log($"UXML file generated: {uxmlSavePath}");
    }

    /// <summary>
    /// Convert HTML string + CSS string to VisualElement and add to UIDocument in real-time
    /// </summary>
    /// <param name="htmlContent">HTML content</param>
    /// <param name="cssContent">CSS content</param>
    /// <param name="uiDocument">UIDocument to add elements to</param>
    public static void ConvertHtmlToUxml(string htmlContent, string cssContent, UnityEngine.UIElements.UIDocument uiDocument)
    {
        if (uiDocument == null)
        {
            Debug.LogError("UIDocument cannot be null");
            return;
        }

        // 1. Convert HTML and CSS to VisualElement tree
        VisualElement rootVE = ConvertHtmlToVisualElement(htmlContent, cssContent);

        // 2. Clear UIDocument root element
        uiDocument.rootVisualElement.Clear();

        // 3. Add converted VisualElement to UIDocument
        uiDocument.rootVisualElement.Add(rootVE);

        Debug.Log("HTML converted to VisualElement and added to UIDocument successfully");
    }

    /// <summary>
    /// Apply responsive styles based on current window size
    /// </summary>
    /// <param name="root">Root VisualElement</param>
    /// <param name="convertedTree">ConvertedVisualTree instance</param>
    private static void ApplyResponsiveStyles(UnityEngine.UIElements.VisualElement root, ConvertedVisualTree convertedTree)
    {
        // Use Screen.width to get the current window width, which updates when the window is resized
        float width = Screen.width;
        
        // Apply media queries in order (specificity matters)
        foreach (var mediaQuery in convertedTree.mediaQueries.OrderBy(mq => mq.maxWidth))
        {
            if (mediaQuery.Matches(width))
            {
                ApplyMediaQueryStyles(root, mediaQuery.styles, convertedTree);
            }
            else
            {
                // When media query no longer matches, restore original styles
                RestoreOriginalStyles(root, mediaQuery.styles, convertedTree);
            }
        }
    }

    /// <summary>
    /// Apply styles from a media query to elements
    /// </summary>
    /// <param name="element">Root VisualElement</param>
    /// <param name="mediaStyles">Media query styles</param>
    /// <param name="convertedTree">ConvertedVisualTree instance</param>
    private static void ApplyMediaQueryStyles(UnityEngine.UIElements.VisualElement element, Dictionary<string, Dictionary<string, string>> mediaStyles, ConvertedVisualTree convertedTree)
    {
        // Apply styles to current element
        foreach (var styleKvp in mediaStyles)
        {
            string selector = styleKvp.Key;
            Dictionary<string, string> styles = styleKvp.Value;

            // Check if element matches selector
            if (ElementMatchesSelector(element, selector, convertedTree))
            {
                // Save original styles before applying media query styles
                SaveOriginalStyles(element, styles, convertedTree);
                // Apply styles to element
                ApplyStylesToElement(element, styles, convertedTree);
            }
        }

        // Recursively apply to child elements
        foreach (var child in element.Children())
        {
            ApplyMediaQueryStyles(child, mediaStyles, convertedTree);
        }
    }

    /// <summary>
    /// Save original styles for an element before applying media query styles
    /// </summary>
    /// <param name="element">VisualElement to save styles for</param>
    /// <param name="styles">Styles that will be applied</param>
    /// <param name="convertedTree">ConvertedVisualTree instance</param>
    private static void SaveOriginalStyles(UnityEngine.UIElements.VisualElement element, Dictionary<string, string> styles, ConvertedVisualTree convertedTree)
    {
        // Create a dictionary to store original styles if it doesn't exist
        if (!convertedTree.originalStyles.ContainsKey(element))
        {
            convertedTree.originalStyles[element] = new Dictionary<string, object>();
        }

        // Save original styles for each property that will be modified
        foreach (var styleKvp in styles)
        {
            string property = styleKvp.Key.ToLowerInvariant();
            
            // Only save styles that haven't been saved before
            if (!convertedTree.originalStyles[element].ContainsKey(property))
            {
                // Save original style based on property name
                switch (property)
                {
                    case "flex-direction":
                        convertedTree.originalStyles[element][property] = element.style.flexDirection.value;
                        break;
                    case "font-size":
                        convertedTree.originalStyles[element][property] = element.style.fontSize.value;
                        break;
                    case "gap":
                        // Gap is stored in userData, so save the original userData
                        convertedTree.originalStyles[element][property] = element.userData;
                        break;
                    case "height":
                        convertedTree.originalStyles[element][property] = element.style.height.value;
                        break;
                    case "padding":
                        // Save individual padding properties
                        convertedTree.originalStyles[element]["padding-top"] = element.style.paddingTop.value;
                        convertedTree.originalStyles[element]["padding-bottom"] = element.style.paddingBottom.value;
                        convertedTree.originalStyles[element]["padding-left"] = element.style.paddingLeft.value;
                        convertedTree.originalStyles[element]["padding-right"] = element.style.paddingRight.value;
                        break;
                    case "padding-top":
                        convertedTree.originalStyles[element][property] = element.style.paddingTop.value;
                        break;
                    case "padding-bottom":
                        convertedTree.originalStyles[element][property] = element.style.paddingBottom.value;
                        break;
                    case "padding-left":
                        convertedTree.originalStyles[element][property] = element.style.paddingLeft.value;
                        break;
                    case "padding-right":
                        convertedTree.originalStyles[element][property] = element.style.paddingRight.value;
                        break;
                    case "margin":
                        // Save individual margin properties
                        convertedTree.originalStyles[element]["margin-top"] = element.style.marginTop.value;
                        convertedTree.originalStyles[element]["margin-bottom"] = element.style.marginBottom.value;
                        convertedTree.originalStyles[element]["margin-left"] = element.style.marginLeft.value;
                        convertedTree.originalStyles[element]["margin-right"] = element.style.marginRight.value;
                        break;
                    case "margin-top":
                        convertedTree.originalStyles[element][property] = element.style.marginTop.value;
                        break;
                    case "margin-bottom":
                        convertedTree.originalStyles[element][property] = element.style.marginBottom.value;
                        break;
                    case "margin-left":
                        convertedTree.originalStyles[element][property] = element.style.marginLeft.value;
                        break;
                    case "margin-right":
                        convertedTree.originalStyles[element][property] = element.style.marginRight.value;
                        break;
                    case "background-color":
                        convertedTree.originalStyles[element][property] = element.style.backgroundColor.value;
                        break;
                    case "color":
                        convertedTree.originalStyles[element][property] = element.style.color.value;
                        break;
                    case "font-weight":
                        convertedTree.originalStyles[element][property] = element.style.unityFontStyleAndWeight.value;
                        break;
                    case "text-align":
                        convertedTree.originalStyles[element][property] = element.style.unityTextAlign.value;
                        break;
                    case "width":
                        convertedTree.originalStyles[element][property] = element.style.width.value;
                        break;
                    case "min-width":
                        convertedTree.originalStyles[element][property] = element.style.minWidth.value;
                        break;
                    case "max-width":
                        convertedTree.originalStyles[element][property] = element.style.maxWidth.value;
                        break;
                    case "min-height":
                        convertedTree.originalStyles[element][property] = element.style.minHeight.value;
                        break;
                    case "max-height":
                        convertedTree.originalStyles[element][property] = element.style.maxHeight.value;
                        break;
                    case "position":
                        convertedTree.originalStyles[element][property] = element.style.position.value;
                        break;
                    case "top":
                        convertedTree.originalStyles[element][property] = element.style.top.value;
                        break;
                    case "right":
                        convertedTree.originalStyles[element][property] = element.style.right.value;
                        break;
                    case "bottom":
                        convertedTree.originalStyles[element][property] = element.style.bottom.value;
                        break;
                    case "left":
                        convertedTree.originalStyles[element][property] = element.style.left.value;
                        break;
                    case "display":
                        convertedTree.originalStyles[element][property] = element.style.display.value;
                        break;
                    case "flex-grow":
                        convertedTree.originalStyles[element][property] = element.style.flexGrow.value;
                        break;
                    case "align-items":
                        convertedTree.originalStyles[element][property] = element.style.alignItems.value;
                        break;
                    case "align-self":
                        convertedTree.originalStyles[element][property] = element.style.alignSelf.value;
                        break;
                    case "justify-content":
                        convertedTree.originalStyles[element][property] = element.style.justifyContent.value;
                        break;
                    case "white-space":
                        convertedTree.originalStyles[element][property] = element.style.whiteSpace.value;
                        break;
                    case "letter-spacing":
                        convertedTree.originalStyles[element][property] = element.style.letterSpacing.value;
                        break;
                    case "opacity":
                        convertedTree.originalStyles[element][property] = element.style.opacity.value;
                        break;
                }
            }
        }
    }

    /// <summary>
    /// Restore original styles for elements when media queries no longer match
    /// </summary>
    /// <param name="element">Root VisualElement</param>
    /// <param name="mediaStyles">Media query styles that were applied</param>
    /// <param name="convertedTree">ConvertedVisualTree instance</param>
    private static void RestoreOriginalStyles(UnityEngine.UIElements.VisualElement element, Dictionary<string, Dictionary<string, string>> mediaStyles, ConvertedVisualTree convertedTree)
    {
        // Restore styles for current element
        foreach (var styleKvp in mediaStyles)
        {
            string selector = styleKvp.Key;
            Dictionary<string, string> styles = styleKvp.Value;

            // Check if element matches selector
            if (ElementMatchesSelector(element, selector, convertedTree))
            {
                // Restore original styles for element
                RestoreElementStyles(element, styles, convertedTree);
            }
        }

        // Recursively restore to child elements
        foreach (var child in element.Children())
        {
            RestoreOriginalStyles(child, mediaStyles, convertedTree);
        }
    }

    /// <summary>
    /// Restore original styles for a single element
    /// </summary>
    /// <param name="element">VisualElement to restore styles for</param>
    /// <param name="styles">Styles that were applied</param>
    private static void RestoreElementStyles(UnityEngine.UIElements.VisualElement element, Dictionary<string, string> styles, ConvertedVisualTree convertedTree)
    {
        // Check if we have original styles for this element
        if (convertedTree.originalStyles.ContainsKey(element))
        {
            // Restore original styles for each property that was modified
            foreach (var styleKvp in styles)
            {
                string property = styleKvp.Key.ToLowerInvariant();
                
                // Check if we have the original style for this property
                if (convertedTree.originalStyles[element].ContainsKey(property))
                {
                    // Restore original style based on property name
                    switch (property)
                    {
                        case "flex-direction":
                            element.style.flexDirection = (FlexDirection)convertedTree.originalStyles[element][property];
                            break;
                        case "font-size":
                            element.style.fontSize = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "gap":
                            // Restore original userData for gap
                            element.userData = convertedTree.originalStyles[element][property];
                            break;
                        case "height":
                            element.style.height = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "padding":
                            // Restore individual padding properties
                            if (convertedTree.originalStyles[element].ContainsKey("padding-top"))
                                element.style.paddingTop = (Length)convertedTree.originalStyles[element]["padding-top"];
                            if (convertedTree.originalStyles[element].ContainsKey("padding-bottom"))
                                element.style.paddingBottom = (Length)convertedTree.originalStyles[element]["padding-bottom"];
                            if (convertedTree.originalStyles[element].ContainsKey("padding-left"))
                                element.style.paddingLeft = (Length)convertedTree.originalStyles[element]["padding-left"];
                            if (convertedTree.originalStyles[element].ContainsKey("padding-right"))
                                element.style.paddingRight = (Length)convertedTree.originalStyles[element]["padding-right"];
                            break;
                        case "padding-top":
                            element.style.paddingTop = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "padding-bottom":
                            element.style.paddingBottom = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "padding-left":
                            element.style.paddingLeft = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "padding-right":
                            element.style.paddingRight = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "margin":
                            // Restore individual margin properties
                            if (convertedTree.originalStyles[element].ContainsKey("margin-top"))
                                element.style.marginTop = (Length)convertedTree.originalStyles[element]["margin-top"];
                            if (convertedTree.originalStyles[element].ContainsKey("margin-bottom"))
                                element.style.marginBottom = (Length)convertedTree.originalStyles[element]["margin-bottom"];
                            if (convertedTree.originalStyles[element].ContainsKey("margin-left"))
                                element.style.marginLeft = (Length)convertedTree.originalStyles[element]["margin-left"];
                            if (convertedTree.originalStyles[element].ContainsKey("margin-right"))
                                element.style.marginRight = (Length)convertedTree.originalStyles[element]["margin-right"];
                            break;
                        case "margin-top":
                            element.style.marginTop = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "margin-bottom":
                            element.style.marginBottom = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "margin-left":
                            element.style.marginLeft = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "margin-right":
                            element.style.marginRight = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "background-color":
                            element.style.backgroundColor = (Color)convertedTree.originalStyles[element][property];
                            break;
                        case "color":
                            element.style.color = (Color)convertedTree.originalStyles[element][property];
                            break;
                        case "font-weight":
                            element.style.unityFontStyleAndWeight = (FontStyle)convertedTree.originalStyles[element][property];
                            break;
                        case "text-align":
                            element.style.unityTextAlign = (TextAnchor)convertedTree.originalStyles[element][property];
                            break;
                        case "width":
                            element.style.width = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "min-width":
                            element.style.minWidth = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "max-width":
                            element.style.maxWidth = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "min-height":
                            element.style.minHeight = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "max-height":
                            element.style.maxHeight = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "position":
                            element.style.position = (Position)convertedTree.originalStyles[element][property];
                            break;
                        case "top":
                            element.style.top = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "right":
                            element.style.right = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "bottom":
                            element.style.bottom = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "left":
                            element.style.left = (Length)convertedTree.originalStyles[element][property];
                            break;
                        case "display":
                            element.style.display = (DisplayStyle)convertedTree.originalStyles[element][property];
                            break;
                        case "flex-grow":
                            element.style.flexGrow = (float)convertedTree.originalStyles[element][property];
                            break;
                        case "align-items":
                            element.style.alignItems = (Align)convertedTree.originalStyles[element][property];
                            break;
                        case "align-self":
                            element.style.alignSelf = (Align)convertedTree.originalStyles[element][property];
                            break;
                        case "justify-content":
                            element.style.justifyContent = (Justify)convertedTree.originalStyles[element][property];
                            break;
                        case "white-space":
                            element.style.whiteSpace = (WhiteSpace)convertedTree.originalStyles[element][property];
                            break;
                        case "letter-spacing":
                            element.style.letterSpacing = (float)convertedTree.originalStyles[element][property];
                            break;
                        case "opacity":
                            element.style.opacity = (float)convertedTree.originalStyles[element][property];
                            break;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Check if element matches a CSS selector
    /// </summary>
    /// <param name="element">VisualElement to check</param>
    /// <param name="selector">CSS selector</param>
    /// <returns>True if element matches selector</returns>
    private static bool ElementMatchesSelector(UnityEngine.UIElements.VisualElement element, string selector, ConvertedVisualTree convertedTree)
    {
        if (selector.StartsWith("."))
        {
            // Class selector
            string className = selector.TrimStart('.');
            return element.ClassListContains(className);
        }
        else if (selector.StartsWith("#"))
        {
            // ID selector
            string id = selector.TrimStart('#');
            return element.name == id;
        }
        else if (selector.Contains(","))
        {
            // Multiple selectors separated by commas
            string[] selectors = selector.Split(',');
            foreach (string subSelector in selectors)
            {
                if (ElementMatchesSelector(element, subSelector.Trim(), convertedTree))
                {
                    return true;
                }
            }
            return false;
        }
        else if (selector.Contains("::"))
        {
            // Selector with pseudo-element (e.g., input::placeholder)
            string[] parts = selector.Split(new string[] { "::" }, StringSplitOptions.None);
            string tagSelector = parts[0].Trim();
            // For now, just check if the element matches the tag selector
            // We'll handle pseudo-elements separately
            return ElementMatchesSelector(element, tagSelector, convertedTree);
        }
        else if (selector.Contains(":"))
        {
            // Selector with pseudo-class (e.g., input:focus)
            string[] parts = selector.Split(':');
            string tagSelector = parts[0].Trim();
            // For now, just check if the element matches the tag selector
            // We'll handle pseudo-classes separately
            return ElementMatchesSelector(element, tagSelector, convertedTree);
        }
        else
        {
            // Tag selector
            // Check if element name starts with the selector followed by a hyphen (e.g., div-123456)
            // or if it's an unknown tag (e.g., unknown-tag-span)
            // or if the element's type corresponds to the HTML tag
            bool nameMatches = element.name.StartsWith(selector + "-", System.StringComparison.OrdinalIgnoreCase) ||
                              element.name.StartsWith("unknown-tag-" + selector, System.StringComparison.OrdinalIgnoreCase);

            // Check if the element's type corresponds to the HTML tag
            //if (!nameMatches && HtmlTagToVisualElementType.ContainsKey(selector))
            //{
            //    Type expectedType = HtmlTagToVisualElementType[selector];
            //    return expectedType.IsAssignableFrom(element.GetType());
            //}
            if (!nameMatches && !string.IsNullOrEmpty(selector))
        {
            string tag = string.Empty;
            if (convertedTree.HtmlVisualElementToTag.TryGetValue(element, out tag))
            {
                if (string.Compare(tag, selector, true) == 0)
                    return true;
            }
        }

            return nameMatches;
        }
    }

    /// <summary>
    /// Apply CSS styles to a VisualElement
    /// </summary>
    /// <param name="element">VisualElement to apply styles to</param>
    /// <param name="styles">Dictionary of CSS properties and values</param>
    /// <param name="convertedTree">ConvertedVisualTree instance</param>
    private static void ApplyStylesToElement(UnityEngine.UIElements.VisualElement element, Dictionary<string, string> styles, ConvertedVisualTree convertedTree)
    {
        // Create a base CSS variables dictionary (empty for now)
        Dictionary<string, string> cssVariables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        
        foreach (var styleKvp in styles)
        {
            string property = styleKvp.Key;
            string value = styleKvp.Value;

            // Apply style property using the existing ApplyStyleProperty method
            // This allows us to support all CSS properties that are already implemented
            ApplyStyleProperty(element, property, value, cssVariables, convertedTree);
        }
    }

    /// <summary>
    /// Recursively build VisualElement tree
    /// </summary>
    private static void RecursivelyBuildVisualTree(HtmlNode htmlNode, VisualElement parentVE, Dictionary<string, Dictionary<string, string>> cssStyleMap, Dictionary<string, string> baseCssVariables, Dictionary<string, Dictionary<string, string>> cssVariablesBySelector, ConvertedVisualTree convertedTree)
    {
        // Skip empty text nodes
        if (htmlNode.NodeType == HtmlNodeType.Text && string.IsNullOrWhiteSpace(htmlNode.InnerText))
            return;

        // 1. Create VisualElement for current node
        VisualElement currentVE = CreateVisualElementFromHtmlNode(htmlNode, convertedTree);
        if (currentVE == null) return;

        // 2. Create CSS variables for this element (base + any class-specific variables)
        Dictionary<string, string> elementCssVariables = new Dictionary<string, string>(baseCssVariables, StringComparer.OrdinalIgnoreCase);
        
        // Apply class-specific CSS variables
        if (htmlNode.Attributes["class"] != null)
        {
            string[] classes = htmlNode.Attributes["class"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (string className in classes)
            {
                string classSelector = "." + className;
                if (cssVariablesBySelector.ContainsKey(classSelector))
                {
                    foreach (var kvp in cssVariablesBySelector[classSelector])
                    {
                        elementCssVariables[kvp.Key] = kvp.Value;
                    }
                }
            }
        }

        // 2. Apply HTML attributes (id/class/style)
        ApplyHtmlAttributesToVE(htmlNode, currentVE, elementCssVariables, convertedTree);

        // 3. Apply CSS styles
        ApplyCssStylesToVE(currentVE, cssStyleMap, elementCssVariables, cssVariablesBySelector, convertedTree);

        // 4. Process child nodes
        foreach (HtmlNode childNode in htmlNode.ChildNodes)
        {
            RecursivelyBuildVisualTree(childNode, currentVE, cssStyleMap, elementCssVariables, cssVariablesBySelector, convertedTree);
        }

        // 5. Apply gap if parent has gap property set
        if (parentVE.userData is Tuple<StyleLength, string> gapData && gapData.Item2 == "gap")
        {
            StyleLength gapValue = gapData.Item1;
            // Apply gap as margin to child elements
            currentVE.style.marginLeft = gapValue;
            currentVE.style.marginTop = gapValue;
        }
        
        // 6. Apply grid-template-columns if parent has it set
        if (parentVE.userData is Tuple<string, string> gridData && gridData.Item1 == "grid-template-columns")
        {
            string minWidth = gridData.Item2;
            // Set min width for child elements
            try
            {
                currentVE.style.minWidth = ParseLength(minWidth);
                currentVE.style.flexGrow = 1;
                currentVE.style.flexShrink = 1;
            }
            catch {}
        }

        // 6. Add to parent node
        parentVE.Add(currentVE);
    }
    

    
    /// <summary>
    /// Adjust layouts recursively for all elements
    /// </summary>
    /// <param name="element">Root VisualElement</param>
    private static void AdjustLayoutsRecursively(VisualElement element, ConvertedVisualTree convertedTree)
    {
        // Adjust layout for current element
        AdjustParentFlexDirectionBasedOnChildren(element, convertedTree);
        
        // Recursively adjust layouts for child elements
        foreach (var child in element.Children())
        {
            AdjustLayoutsRecursively(child, convertedTree);
        }
    }

    /// <summary>
    /// Create VisualElement from HTML node
    /// </summary>
    private static VisualElement CreateVisualElementFromHtmlNode(HtmlNode htmlNode, ConvertedVisualTree convertedTree)
    {

        // Element node
        string tagName = htmlNode.Name;

        // Skip script tags - they should not be converted to VisualElement
        if (tagName.Equals("script", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        // Text node
        if (htmlNode.NodeType == HtmlNodeType.Text)
        {
            Label textLabel = new Label(htmlNode.InnerText.Trim());
            if (HtmlTagToVisualElementType.ContainsKey(tagName))
                textLabel.name = $"{tagName}-{Guid.NewGuid().ToString("N").Substring(0, 6)}";
            else
                textLabel.name = $"unknown-tag-{tagName}";
            convertedTree.HtmlVisualElementToTag[textLabel] = tagName;
            // Ensure all text nodes have automatic text wrapping
            textLabel.style.whiteSpace = WhiteSpace.Normal;
            textLabel.style.flexGrow = 1;
            return textLabel;
        }

        VisualElement ve;
        
        if (!HtmlTagToVisualElementType.TryGetValue(tagName, out Type veType))
        {
            // Unknown tag defaults to VisualElement
            ve = new VisualElement();
            ve.name = $"unknown-tag-{tagName}";
        }
        else
        {
            ve = (VisualElement)Activator.CreateInstance(veType);
            ve.name = $"{tagName}-{Guid.NewGuid().ToString("N").Substring(0, 6)}";
        }
        convertedTree.HtmlVisualElementToTag[ve] = tagName;

        // Handle tag-specific attributes (img src, a href, etc.)
        switch (tagName.ToLower())
        {
            case "img":
                if (htmlNode.Attributes["src"] != null)
                {
                    (ve as Image).image = LoadImageFromUrl(htmlNode.Attributes["src"].Value);
                }
                break;
            case "a":
                if (htmlNode.Attributes["href"] != null)
                {
                    ve.userData = htmlNode.Attributes["href"].Value;
                    (ve as Button).text = htmlNode.InnerText.Trim();
                }
                break;
            case "input":
                if (htmlNode.Attributes["placeholder"] != null)
                {
                    (ve as TextField).value = htmlNode.Attributes["placeholder"].Value;
                }
                break;
            case "h1":
            case "h2":
            case "h3":
                (ve as Label).style.unityFontStyleAndWeight = FontStyle.Bold;
                break;
            case "p":
                // Ensure p tag elements have automatic text wrapping
                if (ve is Label label)
                {
                    label.style.whiteSpace = WhiteSpace.Normal;
                    label.style.flexGrow = 1;
                }
                break;
        }

        return ve;
    }

    /// <summary>
    /// Apply HTML attributes to VisualElement (id/class/style)
    /// </summary>
    private static void ApplyHtmlAttributesToVE(HtmlNode htmlNode, VisualElement ve, Dictionary<string, string> cssVariables, ConvertedVisualTree convertedTree)
    {
        // Apply id
        if (htmlNode.Attributes["id"] != null)
        {
            ve.name = htmlNode.Attributes["id"].Value;
            ve.AddToClassList(htmlNode.Attributes["id"].Value);
        }

        // Apply class
        if (htmlNode.Attributes["class"] != null)
        {
            string[] classes = htmlNode.Attributes["class"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (string cls in classes)
            {
                ve.AddToClassList(cls);
            }
        }

        // Apply inline style
        if (htmlNode.Attributes["style"] != null)
        {
            string[] inlineStyles = htmlNode.Attributes["style"].Value.Split(';', StringSplitOptions.RemoveEmptyEntries);
            foreach (string style in inlineStyles)
            {
                string[] keyValue = style.Split(':', StringSplitOptions.RemoveEmptyEntries);
                if (keyValue.Length != 2) continue;
                string cssKey = keyValue[0].Trim();
                string cssValue = keyValue[1].Trim();
                ApplyStyleProperty(ve, cssKey, cssValue, cssVariables, convertedTree);
            }
        }
    }

    /// <summary>
    /// Apply CSS styles to VisualElement based on selector matching
    /// </summary>
    private static void ApplyCssStylesToVE(VisualElement ve, Dictionary<string, Dictionary<string, string>> cssStyleMap, Dictionary<string, string> cssVariables, Dictionary<string, Dictionary<string, string>> cssVariablesBySelector, ConvertedVisualTree convertedTree)
    {
        // Apply styles from CSS selectors that match the element
        foreach (var selectorStyles in cssStyleMap)
        {
            string selector = selectorStyles.Key;
            Dictionary<string, string> styles = selectorStyles.Value;

            // Check if element matches the selector
            if (ElementMatchesSelector(ve, selector, convertedTree))
            {
                // Apply styles
                foreach (var styleKvp in styles)
                {
                    string property = styleKvp.Key;
                    string value = styleKvp.Value;
                    ApplyStyleProperty(ve, property, value, cssVariables, convertedTree);
                }
            }
        }

        // Check if element has hover styles
        foreach (var hoverStyleKvp in convertedTree.hoverStylesMap)
        {
            string selector = hoverStyleKvp.Key;
            if (ElementMatchesSelector(ve, selector, convertedTree))
            {
                // Add mouse hover event listeners
                ve.RegisterCallback<MouseEnterEvent>(evt => OnMouseEnter(evt, ve, selector, convertedTree));
                ve.RegisterCallback<MouseLeaveEvent>(evt => OnMouseLeave(evt, ve, selector, convertedTree));
                break;
            }
        }
    }

    /// <summary>
    /// Handle mouse enter event for hover effects
    /// </summary>
    private static void OnMouseEnter(MouseEnterEvent evt, VisualElement ve, string selector, ConvertedVisualTree convertedTree)
    {
        if (convertedTree.hoverStylesMap.TryGetValue(selector, out Dictionary<string, string> hoverStyles))
        {
            // Save original styles before applying hover styles
            SaveHoverOriginalStyles(ve, hoverStyles, convertedTree);
            
            // Apply hover styles
            foreach (var styleKvp in hoverStyles)
            {
                string property = styleKvp.Key;
                string value = styleKvp.Value;
                Dictionary<string, string> cssVariables = new Dictionary<string, string>();
                ApplyStyleProperty(ve, property, value, cssVariables, convertedTree);
            }
        }
    }

    /// <summary>
    /// Handle mouse leave event for hover effects
    /// </summary>
    private static void OnMouseLeave(MouseLeaveEvent evt, VisualElement ve, string selector, ConvertedVisualTree convertedTree)
    {
        if (convertedTree.hoverStylesMap.TryGetValue(selector, out Dictionary<string, string> hoverStyles))
        {
            // Restore original styles
            RestoreHoverOriginalStyles(ve, hoverStyles, convertedTree);
        }
    }

    /// <summary>
    /// Save original styles before applying hover styles
    /// </summary>
    private static void SaveHoverOriginalStyles(VisualElement ve, Dictionary<string, string> hoverStyles, ConvertedVisualTree convertedTree)
    {
        // Create a dictionary to store original styles if it doesn't exist
        if (!convertedTree.originalHoverStyles.ContainsKey(ve))
        {
            convertedTree.originalHoverStyles[ve] = new Dictionary<string, object>();
        }

        // Save original styles for each property that will be modified
        foreach (var styleKvp in hoverStyles)
        {
            string property = styleKvp.Key.ToLowerInvariant();
            
            // Only save styles that haven't been saved before
            if (!convertedTree.originalHoverStyles[ve].ContainsKey(property))
            {
                // Save original style based on property name
                switch (property)
                {
                    case "transform":
                        convertedTree.originalHoverStyles[ve][property] = ve.transform.position;
                        break;
                    case "box-shadow":
                        //originalHoverStyles[ve]["unityShadowColor"] = ve.style.unityShadowColor.value;
                        //originalHoverStyles[ve]["unityShadowOffset"] = ve.style.unityShadowOffset.value;
                        //originalHoverStyles[ve]["unityShadowBlurRadius"] = ve.style.unityShadowBlurRadius.value;
                        //originalHoverStyles[ve]["unityShadowSpread"] = ve.style.unityShadowSpread.value;
                        break;
                    case "background-color":
                        convertedTree.originalHoverStyles[ve][property] = ve.style.backgroundColor.value;
                        break;
                    case "color":
                        convertedTree.originalHoverStyles[ve][property] = ve.style.color.value;
                        break;
                    case "border-radius":
                        convertedTree.originalHoverStyles[ve]["borderTopLeftRadius"] = ve.style.borderTopLeftRadius.value;
                        convertedTree.originalHoverStyles[ve]["borderTopRightRadius"] = ve.style.borderTopRightRadius.value;
                        convertedTree.originalHoverStyles[ve]["borderBottomLeftRadius"] = ve.style.borderBottomLeftRadius.value;
                        convertedTree.originalHoverStyles[ve]["borderBottomRightRadius"] = ve.style.borderBottomRightRadius.value;
                        break;
                    case "padding":
                        convertedTree.originalHoverStyles[ve]["paddingTop"] = ve.style.paddingTop.value;
                        convertedTree.originalHoverStyles[ve]["paddingBottom"] = ve.style.paddingBottom.value;
                        convertedTree.originalHoverStyles[ve]["paddingLeft"] = ve.style.paddingLeft.value;
                        convertedTree.originalHoverStyles[ve]["paddingRight"] = ve.style.paddingRight.value;
                        break;
                    case "margin":
                        convertedTree.originalHoverStyles[ve]["marginTop"] = ve.style.marginTop.value;
                        convertedTree.originalHoverStyles[ve]["marginBottom"] = ve.style.marginBottom.value;
                        convertedTree.originalHoverStyles[ve]["marginLeft"] = ve.style.marginLeft.value;
                        convertedTree.originalHoverStyles[ve]["marginRight"] = ve.style.marginRight.value;
                        break;
                    case "font-size":
                        convertedTree.originalHoverStyles[ve][property] = ve.style.fontSize.value;
                        break;
                    case "font-weight":
                        convertedTree.originalHoverStyles[ve][property] = ve.style.unityFontStyleAndWeight.value;
                        break;
                    case "text-align":
                        convertedTree.originalHoverStyles[ve][property] = ve.style.unityTextAlign.value;
                        break;
                    case "width":
                        convertedTree.originalHoverStyles[ve][property] = ve.style.width.value;
                        break;
                    case "height":
                        convertedTree.originalHoverStyles[ve][property] = ve.style.height.value;
                        break;
                    case "opacity":
                        convertedTree.originalHoverStyles[ve][property] = ve.style.opacity.value;
                        break;
                }
            }
        }
    }

    /// <summary>
    /// Restore original styles after hover
    /// </summary>
    private static void RestoreHoverOriginalStyles(VisualElement ve, Dictionary<string, string> hoverStyles, ConvertedVisualTree convertedTree)
    {
        // Check if we have original styles for this element
        if (convertedTree.originalHoverStyles.ContainsKey(ve))
        {
            // Restore original styles for each property that was modified
            foreach (var styleKvp in hoverStyles)
            {
                string property = styleKvp.Key.ToLowerInvariant();
                
                // Check if we have the original style for this property
                if (convertedTree.originalHoverStyles[ve].ContainsKey(property))
                {
                    // Restore original style based on property name
                    switch (property)
                    {
                        case "transform":
                            ve.transform.position = (Vector3)convertedTree.originalHoverStyles[ve][property];
                            break;
                        case "box-shadow":
                            //if (originalHoverStyles[ve].ContainsKey("unityShadowColor"))
                            //    ve.style.unityShadowColor = (Color)originalHoverStyles[ve]["unityShadowColor"];
                            //if (originalHoverStyles[ve].ContainsKey("unityShadowOffset"))
                            //    ve.style.unityShadowOffset = (Vector2)originalHoverStyles[ve]["unityShadowOffset"];
                            //if (originalHoverStyles[ve].ContainsKey("unityShadowBlurRadius"))
                            //    ve.style.unityShadowBlurRadius = (float)originalHoverStyles[ve]["unityShadowBlurRadius"];
                            //if (originalHoverStyles[ve].ContainsKey("unityShadowSpread"))
                            //    ve.style.unityShadowSpread = (float)originalHoverStyles[ve]["unityShadowSpread"];
                            break;
                        case "background-color":
                            ve.style.backgroundColor = (Color)convertedTree.originalHoverStyles[ve][property];
                            break;
                        case "color":
                            ve.style.color = (Color)convertedTree.originalHoverStyles[ve][property];
                            break;
                        case "border-radius":
                            if (convertedTree.originalHoverStyles[ve].ContainsKey("borderTopLeftRadius"))
                                ve.style.borderTopLeftRadius = (Length)convertedTree.originalHoverStyles[ve]["borderTopLeftRadius"];
                            if (convertedTree.originalHoverStyles[ve].ContainsKey("borderTopRightRadius"))
                                ve.style.borderTopRightRadius = (Length)convertedTree.originalHoverStyles[ve]["borderTopRightRadius"];
                            if (convertedTree.originalHoverStyles[ve].ContainsKey("borderBottomLeftRadius"))
                                ve.style.borderBottomLeftRadius = (Length)convertedTree.originalHoverStyles[ve]["borderBottomLeftRadius"];
                            if (convertedTree.originalHoverStyles[ve].ContainsKey("borderBottomRightRadius"))
                                ve.style.borderBottomRightRadius = (Length)convertedTree.originalHoverStyles[ve]["borderBottomRightRadius"];
                            break;
                        case "padding":
                            if (convertedTree.originalHoverStyles[ve].ContainsKey("paddingTop"))
                                ve.style.paddingTop = (Length)convertedTree.originalHoverStyles[ve]["paddingTop"];
                            if (convertedTree.originalHoverStyles[ve].ContainsKey("paddingBottom"))
                                ve.style.paddingBottom = (Length)convertedTree.originalHoverStyles[ve]["paddingBottom"];
                            if (convertedTree.originalHoverStyles[ve].ContainsKey("paddingLeft"))
                                ve.style.paddingLeft = (Length)convertedTree.originalHoverStyles[ve]["paddingLeft"];
                            if (convertedTree.originalHoverStyles[ve].ContainsKey("paddingRight"))
                                ve.style.paddingRight = (Length)convertedTree.originalHoverStyles[ve]["paddingRight"];
                            break;
                        case "margin":
                            if (convertedTree.originalHoverStyles[ve].ContainsKey("marginTop"))
                                ve.style.marginTop = (Length)convertedTree.originalHoverStyles[ve]["marginTop"];
                            if (convertedTree.originalHoverStyles[ve].ContainsKey("marginBottom"))
                                ve.style.marginBottom = (Length)convertedTree.originalHoverStyles[ve]["marginBottom"];
                            if (convertedTree.originalHoverStyles[ve].ContainsKey("marginLeft"))
                                ve.style.marginLeft = (Length)convertedTree.originalHoverStyles[ve]["marginLeft"];
                            if (convertedTree.originalHoverStyles[ve].ContainsKey("marginRight"))
                                ve.style.marginRight = (Length)convertedTree.originalHoverStyles[ve]["marginRight"];
                            break;
                        case "font-size":
                            ve.style.fontSize = (Length)convertedTree.originalHoverStyles[ve][property];
                            break;
                        case "font-weight":
                            ve.style.unityFontStyleAndWeight = (FontStyle)convertedTree.originalHoverStyles[ve][property];
                            break;
                        case "text-align":
                            ve.style.unityTextAlign = (TextAnchor)convertedTree.originalHoverStyles[ve][property];
                            break;
                        case "width":
                            ve.style.width = (Length)convertedTree.originalHoverStyles[ve][property];
                            break;
                        case "height":
                            ve.style.height = (Length)convertedTree.originalHoverStyles[ve][property];
                            break;
                        case "opacity":
                            ve.style.opacity = (float)convertedTree.originalHoverStyles[ve][property];
                            break;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Parse CSS string into selector-style mappings and CSS variables
    /// </summary>
    private static void ParseCss(string cssContent, out Dictionary<string, Dictionary<string, string>> cssStyleMap, out Dictionary<string, Dictionary<string, string>> cssVariablesBySelector, ConvertedVisualTree convertedTree)
    {
        cssStyleMap = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        cssVariablesBySelector = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(cssContent)) return;

        // Preprocess: remove comments
        cssContent = RemoveCssComments(cssContent);

        // Parse CSS rules
        ParseCssRules(cssContent, cssStyleMap, cssVariablesBySelector, convertedTree);
    }

    /// <summary>
    /// Remove CSS comments
    /// </summary>
    private static string RemoveCssComments(string cssContent)
    {
        StringBuilder result = new StringBuilder();
        int i = 0;
        while (i < cssContent.Length)
        {
            if (i + 1 < cssContent.Length && cssContent[i] == '/' && cssContent[i + 1] == '*')
            {
                // Found comment start, skip to comment end
                int endIndex = cssContent.IndexOf("*/", i + 2);
                if (endIndex != -1)
                {
                    i = endIndex + 2;
                }
                else
                {
                    break;
                }
            }
            else
            {
                result.Append(cssContent[i]);
                i++;
            }
        }
        return result.ToString();
    }

    /// <summary>
    /// Parse CSS rules
    /// </summary>
    private static void ParseCssRules(string cssContent, Dictionary<string, Dictionary<string, string>> cssStyleMap, Dictionary<string, Dictionary<string, string>> cssVariablesBySelector, ConvertedVisualTree convertedTree)
    {
        int i = 0;
        int length = cssContent.Length;

        while (i < length)
        {
            // Skip whitespace
            while (i < length && char.IsWhiteSpace(cssContent[i]))
            {
                i++;
            }

            if (i >= length) break;

            // Check if it's an @ rule
            if (cssContent[i] == '@')
            {
                // Handle @keyframes and @media rules
                string ruleStart = cssContent.Substring(i, Math.Min(10, length - i));
                
                if (ruleStart.StartsWith("@keyframes"))
                {
                    // Skip keyframes (Unity UI Toolkit has its own animation system)
                    int ruleEnd = cssContent.IndexOf('{', i);
                    if (ruleEnd != -1)
                    {
                        // Find matching }
                        int braceCount = 1;
                        int j = ruleEnd + 1;
                        while (j < length && braceCount > 0)
                        {
                            if (cssContent[j] == '{') braceCount++;
                            else if (cssContent[j] == '}') braceCount--;
                            j++;
                        }
                        i = j;
                    }
                    else
                    {
                        i++;
                    }
                }
                else if (ruleStart.StartsWith("@media"))
                {
                    // Parse media query condition
                    int ruleEnd = cssContent.IndexOf('{', i);
                    if (ruleEnd != -1)
                    {
                        string mediaCondition = cssContent.Substring(i + 6, ruleEnd - i - 6).Trim();
                        
                        // Find matching }
                        int braceCount = 1;
                        int j = ruleEnd + 1;
                        while (j < length && braceCount > 0)
                        {
                            if (cssContent[j] == '{') braceCount++;
                            else if (cssContent[j] == '}') braceCount--;
                            j++;
                        }
                        
                        // Extract media query content
                        string mediaContent = cssContent.Substring(ruleEnd + 1, j - ruleEnd - 2);
                        
                        // Create a new style map for media query styles
                        Dictionary<string, Dictionary<string, string>> mediaStyleMap = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
                        Dictionary<string, Dictionary<string, string>> mediaVariablesBySelector = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
                        
                        // Parse styles within media query
                        ParseCssRules(mediaContent, mediaStyleMap, mediaVariablesBySelector, convertedTree);
                        
                        // Store media query
                        if (mediaStyleMap.Count > 0)
                        {
                            convertedTree.mediaQueries.Add(new MediaQuery(mediaCondition, mediaStyleMap));
                        }
                        
                        i = j;
                    }
                    else
                    {
                        i++;
                    }
                }
                else
                {
                    // Skip other @ rules
                    int ruleEnd = cssContent.IndexOf('{', i);
                    if (ruleEnd != -1)
                    {
                        // Find matching }
                        int braceCount = 1;
                        int j = ruleEnd + 1;
                        while (j < length && braceCount > 0)
                        {
                            if (cssContent[j] == '{') braceCount++;
                            else if (cssContent[j] == '}') braceCount--;
                            j++;
                        }
                        i = j;
                    }
                    else
                    {
                        i++;
                    }
                }
            }
            else
            {
                // Parse selector
                StringBuilder selectorBuilder = new StringBuilder();
                while (i < length && cssContent[i] != '{')
                {
                    selectorBuilder.Append(cssContent[i]);
                    i++;
                }

                string selectorText = selectorBuilder.ToString().Trim();
                if (string.IsNullOrEmpty(selectorText))
                {
                    i++;
                    continue;
                }

                // Skip {
                if (i < length && cssContent[i] == '{')
                {
                    i++;
                }

                // Parse declaration block
                Dictionary<string, string> declarations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, string> variables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                StringBuilder propertyBuilder = new StringBuilder();
                StringBuilder valueBuilder = new StringBuilder();
                bool inProperty = true;

                while (i < length && cssContent[i] != '}')
                {
                    char c = cssContent[i];

                    if (c == ';')
                    {
                        // End of declaration
                        string property = propertyBuilder.ToString().Trim();
                        string value = valueBuilder.ToString().Trim();
                        if (!string.IsNullOrEmpty(property) && !string.IsNullOrEmpty(value))
                        {
                            if (property.StartsWith("--"))
                            {
                                // Store CSS variable
                                variables[property] = value;
                            }
                            else
                            {
                                declarations[property] = value;
                            }
                        }
                        propertyBuilder.Clear();
                        valueBuilder.Clear();
                        inProperty = true;
                        i++;
                    }
                    else if (c == ':' && inProperty)
                    {
                        // Start of property value
                        inProperty = false;
                        i++;
                    }
                    else
                    {
                        if (inProperty)
                        {
                            propertyBuilder.Append(c);
                        }
                        else
                        {
                            valueBuilder.Append(c);
                        }
                        i++;
                    }
                }

                // Handle last declaration (if not ended with semicolon)
                string lastProperty = propertyBuilder.ToString().Trim();
                string lastValue = valueBuilder.ToString().Trim();
                if (!string.IsNullOrEmpty(lastProperty) && !string.IsNullOrEmpty(lastValue))
                {
                    if (lastProperty.StartsWith("--"))
                    {
                        // Store CSS variable
                        variables[lastProperty] = lastValue;
                    }
                    else
                    {
                        declarations[lastProperty] = lastValue;
                    }
                }

                // Handle multiple selectors (separated by commas)
                string[] selectors = selectorText.Split(',');
                foreach (string selector in selectors)
                {
                    string trimmedSelector = selector.Trim();
                    if (!string.IsNullOrEmpty(trimmedSelector))
                    {
                        // Check if this is a hover selector
                            if (trimmedSelector.Contains(":hover"))
                            {
                                // Store hover styles separately
                                string baseSelector = trimmedSelector.Replace(":hover", "");
                                convertedTree.hoverStylesMap[baseSelector] = declarations;
                            }
                        else
                        {
                            // Regular selector
                            cssStyleMap[trimmedSelector] = declarations;
                            if (variables.Count > 0)
                            {
                                cssVariablesBySelector[trimmedSelector] = variables;
                            }
                        }
                    }
                }

                // Skip }
                if (i < length && cssContent[i] == '}')
                {
                    i++;
                }
            }
        }
    }

    /// <summary>
    /// Generate UXML string from VisualElement
    /// </summary>
    private static void GenerateUxmlFromVisualElement(VisualElement ve, StringBuilder uxmlBuilder, int indentLevel)
    {
        string indent = new string(' ', indentLevel * 2);
        string typeName = ve.GetType().Name;

        uxmlBuilder.AppendLine($"{indent}<ui:{typeName} name=\"{ve.name}\">");

        // Recursively generate child nodes
        foreach (VisualElement child in ve.Children())
        {
            GenerateUxmlFromVisualElement(child, uxmlBuilder, indentLevel + 1);
        }

        uxmlBuilder.AppendLine($"{indent}</ui:{typeName}>");
    }

    /// <summary>
    /// Load image from URL/file path (synchronous implementation, to be extended to async)
    /// </summary>
    private static Texture2D LoadImageFromUrl(string url)
    {
        // Local path
        if (File.Exists(url))
        {
            byte[] imageBytes = File.ReadAllBytes(url);
            Texture2D tex = new Texture2D(2, 2);
            tex.LoadImage(imageBytes);
            return tex;
        }

        // Remote URL (synchronous implementation, temporary)
        Debug.LogWarning("Image loading from URL not implemented, use UnityWebRequest async implementation");
        return null;
    }

    /// <summary>
    /// Get the collected script content from <script> tags
    /// </summary>
    /// <returns>Script content as a string</returns>
    public static string GetScriptContent()
    {
        // This method is no longer supported as scriptContent is now part of ConvertedVisualTree instance
        // Please modify your code to handle script content within the context of each conversion
        return string.Empty;
    }
}