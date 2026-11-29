using Playnite.Behaviors;
using Playnite.Common;
using Playnite.FullscreenApp.ViewModels;
using Playnite.Input;
using Playnite.SDK;
using Playnite.SDK.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;

namespace Playnite.FullscreenApp.Controls.Views
{
    [TemplatePart(Name = "PART_ItemsHost", Type = typeof(ItemsControl))]
    public class Filters : Control
    {
        private FullscreenAppViewModel mainModel;
        private ItemsControl PanelItemsHost;
        private StackPanel ruleEditorPanel;
        private FilterSettings subscribedFilterSettings;
        private FilterRule editingRuleCondition;
        private FilterPresetSettings preEditFilterSettings;
        private bool suppressRuleEditorRefresh;
        private int legacyFiltersStart;
        private int legacyFiltersEnd;
        private int groupCounter;
        private readonly HashSet<int> collapsedRuleGroups = new HashSet<int>();

        static Filters()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(Filters), new FrameworkPropertyMetadata(typeof(Filters)));
        }

        public Filters() : this(FullscreenApplication.Current?.MainModel)
        {
        }

        public Filters(FullscreenAppViewModel mainModel) : base()
        {
            if (DesignerProperties.GetIsInDesignMode(this))
            {
                this.mainModel = DesignMainViewModel.DesignIntance;
            }
            else if (mainModel != null)
            {
                this.mainModel = mainModel;
            }
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            if (subscribedFilterSettings != null)
            {
                subscribedFilterSettings.FilterChanged -= FilterSettings_FilterChanged;
            }

            if (Template == null)
            {
                return;
            }

            PanelItemsHost = Template.FindName("PART_ItemsHost", this) as ItemsControl;
            if (PanelItemsHost == null)
            {
                return;
            }

            PanelItemsHost.InputBindings.Add(new KeyBinding(mainModel.ToggleFiltersCommand, new KeyGesture(Key.Back)));
            PanelItemsHost.InputBindings.Add(new KeyBinding(mainModel.ToggleFiltersCommand, new KeyGesture(Key.Escape)));
            var backInput = new GameControllerInputBinding { Command = mainModel.ToggleFiltersCommand };
            BindingTools.SetBinding(backInput,
                GameControllerInputBinding.ButtonProperty,
                null,
                typeof(GameControllerGesture).GetProperty(nameof(GameControllerGesture.CancellationBinding)));
            PanelItemsHost.InputBindings.Add(backInput);
            BindingTools.SetBinding(PanelItemsHost,
                FocusBahaviors.FocusBindingProperty,
                mainModel,
                nameof(mainModel.FilterPanelVisible));

            var ButtonClear = new ButtonEx();
            ButtonClear.Command = mainModel.ClearFiltersCommand;
            ButtonClear.Content = ResourceProvider.GetString(LOC.ClearLabel);
            ButtonClear.SetResourceReference(ButtonEx.StyleProperty, "FilterPanelButtonEx");
            PanelItemsHost.Items.Add(ButtonClear);

            ruleEditorPanel = CreateRuleEditor();
            PanelItemsHost.Items.Add(ruleEditorPanel);
            subscribedFilterSettings = mainModel.AppSettings.Fullscreen.FilterSettings;
            subscribedFilterSettings.FilterChanged += FilterSettings_FilterChanged;

            legacyFiltersStart = PanelItemsHost.Items.Count;
            AssignBoolFilter(nameof(FilterSettings.IsInstalled), LOC.GameIsInstalledTitle);
            AssignBoolFilter(nameof(FilterSettings.IsUnInstalled), LOC.GameIsUnInstalledTitle);
            AssignBoolFilter(nameof(FilterSettings.Favorite), LOC.GameFavoriteTitle);
            AssignBoolFilter(nameof(FilterSettings.Hidden), LOC.GameHiddenTitle);
            AssignBoolFilter(nameof(FilterSettings.UseAndFilteringStyle), LOC.UseFilterStyleAndTitle);
            AssignFilter(GameField.PluginId, nameof(FilterSettings.Library), LOC.Library);
            AssignFilter(GameField.Platforms, nameof(FilterSettings.Platform), LOC.PlatformTitle);
            AssignFilter(GameField.Categories, nameof(FilterSettings.Category), LOC.CategoryLabel);

            var ButtonAdditional = new ButtonEx();
            ButtonAdditional.Command = mainModel.OpenAdditionalFiltersCommand;
            ButtonAdditional.Content = ResourceProvider.GetString(LOC.AditionalFilters);
            ButtonAdditional.SetResourceReference(ButtonEx.StyleProperty, "FilterPanelNagivationButton");
            BindingTools.SetBinding(
                ButtonAdditional,
                ButtonBase.TagProperty,
                mainModel.AppSettings.Fullscreen.FilterSettings,
                nameof(FullscreenFilterSettings.IsSubAdditionalFilterActive));
            PanelItemsHost.Items.Add(ButtonAdditional);
            legacyFiltersEnd = PanelItemsHost.Items.Count;

            var desc = new TextBlock();
            desc.Text = ResourceProvider.GetString(LOC.MenuSortByTitle);
            desc.SetResourceReference(ButtonEx.StyleProperty, "FilterPanelText");
            PanelItemsHost.Items.Add(desc);

            var SelectSortBy = new ComboBoxEx();
            SelectSortBy.SetResourceReference(ComboBoxEx.StyleProperty, "FilterPanelComboBoxEx");
            SelectSortBy.ItemsSource = ItemsSource.GetEnumSources(typeof(SortOrder));
            SelectSortBy.DisplayMemberPath = nameof(ItemsSource.EnumItem.Name);
            SelectSortBy.SelectedValuePath = nameof(ItemsSource.EnumItem.Value);
            BindingTools.SetBinding(
                SelectSortBy,
                Selector.SelectedValueProperty,
                mainModel.AppSettings.Fullscreen.ViewSettings,
                nameof(FullscreenViewSettings.SortingOrder),
                BindingMode.TwoWay,
                UpdateSourceTrigger.PropertyChanged);
            PanelItemsHost.Items.Add(SelectSortBy);
            AutomationProperties.SetName(SelectSortBy, LOC.MenuSortByTitle.GetLocalized());

            var SelectSortDirection = new ComboBoxEx();
            SelectSortDirection.SetResourceReference(ComboBoxEx.StyleProperty, "FilterPanelComboBoxEx");
            SelectSortDirection.ItemsSource = ItemsSource.GetEnumSources(typeof(SortOrderDirection));
            SelectSortDirection.DisplayMemberPath = nameof(ItemsSource.EnumItem.Name);
            SelectSortDirection.SelectedValuePath = nameof(ItemsSource.EnumItem.Value);
            BindingTools.SetBinding(
                SelectSortDirection,
                Selector.SelectedValueProperty,
                mainModel.AppSettings.Fullscreen.ViewSettings,
                nameof(FullscreenViewSettings.SortingOrderDirection),
                BindingMode.TwoWay,
                UpdateSourceTrigger.PropertyChanged);
            PanelItemsHost.Items.Add(SelectSortDirection);
            AutomationProperties.SetName(SelectSortDirection, LOC.MenuSortByDirection.GetLocalized());

            desc = new TextBlock();
            desc.Text = ResourceProvider.GetString(LOC.SettingsTopPanelFilterPresetsItem);
            desc.SetResourceReference(ButtonEx.StyleProperty, "FilterPanelText");
            PanelItemsHost.Items.Add(desc);

            var ComboFilterPresets = new ComboBoxEx();
            ComboFilterPresets.SetResourceReference(ComboBoxEx.StyleProperty, "FilterPanelComboBoxEx");
            BindingTools.SetBinding(ComboFilterPresets,
                ComboBox.ItemsSourceProperty,
                mainModel,
                nameof(mainModel.SortedFilterPresets));
            BindingTools.SetBinding(ComboFilterPresets,
                ComboBox.SelectedItemProperty,
                mainModel,
                nameof(mainModel.ActiveFilterPreset),
                mode: BindingMode.TwoWay);
            ComboFilterPresets.DisplayMemberPath = nameof(FilterPreset.Name);
            PanelItemsHost.Items.Add(ComboFilterPresets);
            AutomationProperties.SetName(ComboFilterPresets, LOC.SettingsTopPanelFilterPresetsItem.GetLocalized());

            var ButtonSaveFilter = new ButtonEx();
            BindingTools.SetBinding(ButtonSaveFilter,
                ButtonBase.CommandProperty,
                mainModel,
                nameof(mainModel.AddFilterPresetCommand));
            ButtonSaveFilter.SetResourceReference(ButtonEx.ContentTemplateProperty, "FilterPanelAddPresetTemplate");
            ButtonSaveFilter.SetResourceReference(ButtonEx.StyleProperty, "FilterPanelFilterPresetActionButton");
            AutomationProperties.SetName(ButtonSaveFilter, LOC.FilterPresetSave.GetLocalized());

            var ButtonRenameFilter = new ButtonEx();
            BindingTools.SetBinding(ButtonRenameFilter,
                ButtonBase.CommandProperty,
                mainModel,
                nameof(mainModel.RenameFilterPresetCommand));
            BindingTools.SetBinding(ButtonRenameFilter,
                ButtonBase.CommandParameterProperty,
                mainModel,
                nameof(mainModel.ActiveFilterPreset));
            ButtonRenameFilter.SetResourceReference(ButtonEx.ContentTemplateProperty, "FilterPanelRenamePresetTemplate");
            ButtonRenameFilter.SetResourceReference(ButtonEx.StyleProperty, "FilterPanelFilterPresetActionButton");
            AutomationProperties.SetName(ButtonRenameFilter, LOC.RenameTitle.GetLocalized());

            var ButtonDeleteFilter = new ButtonEx();
            BindingTools.SetBinding(ButtonDeleteFilter,
                ButtonBase.CommandProperty,
                mainModel,
                nameof(mainModel.RemoveFilterPresetCommand));
            BindingTools.SetBinding(ButtonDeleteFilter,
                ButtonBase.CommandParameterProperty,
                mainModel,
                nameof(mainModel.ActiveFilterPreset));
            ButtonDeleteFilter.SetResourceReference(ButtonEx.ContentTemplateProperty, "FilterPanelRemovePresetTemplate");
            ButtonDeleteFilter.SetResourceReference(ButtonEx.StyleProperty, "FilterPanelFilterPresetActionButton");
            AutomationProperties.SetName(ButtonDeleteFilter, LOC.DeleteAction.GetLocalized());

            var filterButtonGrid = new UniformGrid { Columns = 3 };
            filterButtonGrid.Children.Add(ButtonSaveFilter);
            filterButtonGrid.Children.Add(ButtonRenameFilter);
            filterButtonGrid.Children.Add(ButtonDeleteFilter);
            PanelItemsHost.Items.Add(filterButtonGrid);
            UpdateRuleModeVisibility();
        }

        private void FilterSettings_FilterChanged(object sender, FilterChangedEventArgs e)
        {
            if (suppressRuleEditorRefresh)
            {
                return;
            }
            if (e.Fields?.Contains(nameof(FilterSettings.Rule)) != true || ruleEditorPanel == null)
            {
                return;
            }

            RebuildRuleEditor(ruleEditorPanel);
            UpdateRuleModeVisibility();
        }

        private StackPanel CreateRuleEditor()
        {
            var settings = mainModel.AppSettings.Fullscreen.FilterSettings;
            NormalizeGroupOperators(settings);
            if (settings.Rule == null)
            {
                var condition = settings.AsPresetSettings();
                condition.Rule = null;
                settings.Rule = new FilterRule
                {
                    Operator = FilterRuleOperator.And,
                    Children = new List<FilterRule> { new FilterRule { Condition = condition, Field = FilterRuleField.None } }
                };
                settings.OnFilterChanged(nameof(FilterSettings.Rule));
            }
            var panel = new StackPanel { Margin = new Thickness(8) };
            RebuildRuleEditor(panel);
            return panel;
        }

        private void RebuildRuleEditor(StackPanel panel)
        {
            panel.Children.Clear();
            groupCounter = 0;
            var root = mainModel.AppSettings.Fullscreen.FilterSettings.Rule;
            if (root != null)
            {
                EnsureIndependentGroups(root);
                foreach (var group in root.Children?.ToList() ?? new List<FilterRule>())
                {
                    AppendRuleRows(panel, group, groupCounter++);
                }
                var add = new ButtonEx { Content = ResourceProvider.GetString(LOC.AdvancedFilterAddGroup) };
                add.SetResourceReference(ButtonEx.StyleProperty, "FilterPanelButtonEx");
                add.SetResourceReference(Control.ForegroundProperty, "TextBrush");
                add.Click += (sender, args) =>
                {
                    root.Children.Add(new FilterRule { Condition = new FilterPresetSettings(), Field = FilterRuleField.None });
                    mainModel.AppSettings.Fullscreen.FilterSettings.OnFilterChanged(nameof(FilterSettings.Rule));
                    RebuildRuleEditor(panel);
                };
                panel.Children.Add(add);
            }
            UpdateRuleModeVisibility();
        }

        private void AppendRuleRows(Panel panel, FilterRule rule, int depth)
        {
            if (rule == null)
            {
                return;
            }

            var content = new StackPanel { Margin = new Thickness(0, 4, 0, 8) };
            var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var groupTitle = new TextBox
            {
                Text = rule.Name.IsNullOrEmpty() ? $"{ResourceProvider.GetString(LOC.AdvancedFilterGroup)} {depth + 1}" : rule.Name,
                Width = 150,
                BorderThickness = new Thickness(0),
                Background = System.Windows.Media.Brushes.Transparent,
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            groupTitle.SetResourceReference(Control.ForegroundProperty, "TextBrush");
            groupTitle.LostFocus += (sender, args) =>
            {
                var name = groupTitle.Text.Trim();
                if (name != rule.Name && !name.IsNullOrEmpty())
                {
                    rule.Name = name;
                    suppressRuleEditorRefresh = true;
                    mainModel.AppSettings.Fullscreen.FilterSettings.OnFilterChanged(nameof(FilterSettings.Rule));
                    suppressRuleEditorRefresh = false;
                }
            };
            row.Children.Add(groupTitle);
            if (depth > 0)
            {
                var operation = new ComboBoxEx { Width = 90 };
                operation.SetResourceReference(ComboBoxEx.StyleProperty, "AdvancedRuleComboBoxEx");
                operation.SetResourceReference(Control.ForegroundProperty, "TextBrush");
                operation.Items.Add(new ComboBoxItem { Content = ResourceProvider.GetString(LOC.AdvancedFilterAnd), Tag = FilterRuleOperator.And });
                operation.Items.Add(new ComboBoxItem { Content = ResourceProvider.GetString(LOC.AdvancedFilterOr), Tag = FilterRuleOperator.Or });
                operation.SelectedItem = operation.Items.Cast<ComboBoxItem>().FirstOrDefault(item => (FilterRuleOperator)item.Tag == rule.Operator) ?? (ComboBoxItem)operation.Items[0];
                operation.SelectionChanged += (sender, args) =>
                {
                    if (operation.SelectedItem is ComboBoxItem selectedItem && selectedItem.Tag is FilterRuleOperator selected)
                    {
                        rule.Operator = selected;
                        mainModel.AppSettings.Fullscreen.FilterSettings.OnFilterChanged(nameof(FilterSettings.Rule));
                    }
                };
                Grid.SetColumn(operation, 1);
                row.Children.Add(operation);
            }

            var remove = new ButtonEx { Content = ResourceProvider.GetString(LOC.AdvancedFilterRemove) };
            remove.SetResourceReference(ButtonEx.StyleProperty, "FilterPanelButtonEx");
            remove.SetResourceReference(Control.ForegroundProperty, "TextBrush");
            Grid.SetColumn(remove, 2);
            remove.Click += (sender, args) =>
            {
                var settings = mainModel.AppSettings.Fullscreen.FilterSettings;
                RemoveRule(settings.Rule, rule);
                var removedIndex = depth;
                collapsedRuleGroups.RemoveWhere(index => index == removedIndex);
                var later = collapsedRuleGroups.Where(index => index > removedIndex).OrderBy(index => index).ToList();
                foreach (var index in later)
                {
                    collapsedRuleGroups.Remove(index);
                    collapsedRuleGroups.Add(index - 1);
                }
                settings.OnFilterChanged(nameof(FilterSettings.Rule));
                RebuildRuleEditor(ruleEditorPanel);
            };
            row.Children.Add(remove);
            foreach (var fieldOption in GetRuleFields())
            {
                if (fieldOption.BooleanField)
                {
                    var toggle = new CheckBoxEx { Content = fieldOption.Name, IsChecked = GetRuleBoolean(rule.Condition, fieldOption.Field) };
                    toggle.SetResourceReference(Control.ForegroundProperty, "TextBrush");
                    toggle.Checked += (sender, args) => SetRuleBoolean(rule, fieldOption.Field, true);
                    toggle.Unchecked += (sender, args) => SetRuleBoolean(rule, fieldOption.Field, false);
                    content.Children.Add(toggle);
                    if (fieldOption.Field == FilterRuleField.UseAndFilteringStyle)
                    {
                        var reverse = new CheckBoxEx { Content = ResourceProvider.GetString(LOC.AdvancedFilterNot), IsChecked = rule.Negate };
                        reverse.SetResourceReference(Control.ForegroundProperty, "TextBrush");
                        reverse.Checked += (sender, args) => SetRuleNegate(rule, true);
                        reverse.Unchecked += (sender, args) => SetRuleNegate(rule, false);
                        content.Children.Add(reverse);
                    }
                }
                else
                {
                    var edit = new ButtonEx { Content = fieldOption.Name };
                    edit.SetResourceReference(ButtonEx.StyleProperty, "FilterPanelNagivationButton");
                    edit.SetResourceReference(Control.ForegroundProperty, "TextBrush");
                    edit.Click += (sender, args) => OpenRuleConditionEditor(rule, fieldOption);
                    content.Children.Add(edit);
                }
            }
            var expander = new Expander
            {
                Header = row,
                Content = content,
                IsExpanded = !collapsedRuleGroups.Contains(depth),
                Margin = new Thickness(0, 3, 0, 6)
            };
            expander.SetResourceReference(Control.ForegroundProperty, "TextBrush");
            expander.Collapsed += (sender, args) => collapsedRuleGroups.Add(depth);
            expander.Expanded += (sender, args) => collapsedRuleGroups.Remove(depth);
            panel.Children.Add(expander);
        }

        private void SetRuleNegate(FilterRule rule, bool value)
        {
            rule.Negate = value;
            mainModel.AppSettings.Fullscreen.FilterSettings.OnFilterChanged(nameof(FilterSettings.Rule));
        }

        private static void EnsureIndependentGroups(FilterRule root)
        {
            if (root?.Children == null) return;
            root.Children.RemoveAll(group => group == null);
            var seenGroups = new List<FilterRule>();
            for (var index = 0; index < root.Children.Count; index++)
            {
                var group = root.Children[index];
                if (seenGroups.Any(item => ReferenceEquals(item, group)))
                {
                    group = group.GetClone();
                    root.Children[index] = group;
                }
                seenGroups.Add(group);
                group.Condition = group.Condition?.GetClone() ?? new FilterPresetSettings();
            }
        }

        private static void NormalizeGroupOperators(FullscreenFilterSettings settings)
        {
            var rule = settings.Rule;
            if (rule?.Operator != FilterRuleOperator.Or || rule.Children?.Any(child => child.Condition == null) != false)
            {
                return;
            }

            foreach (var group in rule.Children.Skip(1))
            {
                group.Operator = FilterRuleOperator.Or;
            }
            rule.Operator = FilterRuleOperator.And;
            settings.OnFilterChanged(nameof(FilterSettings.Rule));
        }

        private RuleFieldOption fieldOptionForRule(FilterRule rule)
        {
            return GetRuleFields().First(item => item.Field == rule.Field);
        }

        private void UpdateRuleModeVisibility()
        {
            if (PanelItemsHost == null || ruleEditorPanel == null)
            {
                return;
            }

            var active = mainModel.AppSettings.Fullscreen.FilterSettings.Rule != null;
            for (var index = legacyFiltersStart; index < legacyFiltersEnd; index++)
            {
                if (PanelItemsHost.Items[index] is FrameworkElement element)
                {
                    element.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
                }
            }
        }

        private static bool RemoveRule(FilterRule parent, FilterRule target)
        {
            if (parent?.Children == null)
            {
                return false;
            }

            if (parent.Children.Remove(target))
            {
                return true;
            }

            return parent.Children.Any(child => RemoveRule(child, target));
        }

        private sealed class RuleFieldOption
        {
            public FilterRuleField Field { get; set; }
            public string Name { get; set; }
            public GameField GameField { get; set; }
            public bool BooleanField { get; set; }
        }

        private List<RuleFieldOption> GetRuleFields()
        {
            var options = new (FilterRuleField Field, string Label, GameField GameField, bool BooleanField)[]
            {
                (FilterRuleField.IsInstalled, LOC.GameIsInstalledTitle, GameField.IsInstalled, true),
                (FilterRuleField.IsUnInstalled, LOC.GameIsUnInstalledTitle, GameField.InstallationStatus, true),
                (FilterRuleField.Favorite, LOC.GameFavoriteTitle, GameField.Favorite, true),
                (FilterRuleField.Hidden, LOC.GameHiddenTitle, GameField.Hidden, true),
                (FilterRuleField.UseAndFilteringStyle, LOC.UseFilterStyleAndTitle, GameField.IsInstalled, true),
                (FilterRuleField.ReleaseYear, LOC.GameReleaseYearTitle, GameField.ReleaseYear, false),
                (FilterRuleField.Platform, LOC.PlatformTitle, GameField.Platforms, false),
                (FilterRuleField.Library, LOC.Library, GameField.PluginId, false),
                (FilterRuleField.Genre, LOC.GenreLabel, GameField.Genres, false),
                (FilterRuleField.Developer, LOC.DeveloperLabel, GameField.Developers, false),
                (FilterRuleField.Publisher, LOC.PublisherLabel, GameField.Publishers, false),
                (FilterRuleField.Category, LOC.CategoryLabel, GameField.Categories, false),
                (FilterRuleField.Tag, LOC.TagLabel, GameField.Tags, false),
                (FilterRuleField.Feature, LOC.FeatureLabel, GameField.Features, false),
                (FilterRuleField.PlayTime, LOC.TimePlayed, GameField.Playtime, false),
                (FilterRuleField.InstallSize, LOC.InstallSizeLabel, GameField.InstallSize, false),
                (FilterRuleField.CompletionStatuses, LOC.CompletionStatus, GameField.CompletionStatus, false),
                (FilterRuleField.Series, LOC.SeriesLabel, GameField.Series, false),
                (FilterRuleField.Region, LOC.RegionLabel, GameField.Regions, false),
                (FilterRuleField.Source, LOC.SourceLabel, GameField.Source, false),
                (FilterRuleField.AgeRating, LOC.AgeRatingLabel, GameField.AgeRatings, false),
                (FilterRuleField.UserScore, LOC.UserScore, GameField.UserScore, false),
                (FilterRuleField.CommunityScore, LOC.CommunityScore, GameField.CommunityScore, false),
                (FilterRuleField.CriticScore, LOC.CriticScore, GameField.CriticScore, false),
                (FilterRuleField.LastActivity, LOC.GameLastActivityTitle, GameField.LastActivity, false),
                (FilterRuleField.RecentActivity, LOC.RecentActivityLabel, GameField.LastActivitySegment, false),
                (FilterRuleField.Added, LOC.DateAddedLabel, GameField.Added, false),
                (FilterRuleField.Modified, LOC.DateModifiedLabel, GameField.Modified, false)
            };
            return options.Select(item => new RuleFieldOption
            {
                Field = item.Field,
                Name = ResourceProvider.GetString(item.Label),
                GameField = item.GameField,
                BooleanField = item.BooleanField
            }).ToList();
        }

        private static FilterRuleField InferRuleField(FilterPresetSettings condition)
        {
            if (condition == null) return FilterRuleField.IsInstalled;
            if (condition.IsInstalled) return FilterRuleField.IsInstalled;
            if (condition.IsUnInstalled) return FilterRuleField.IsUnInstalled;
            if (condition.Favorite) return FilterRuleField.Favorite;
            if (condition.Hidden) return FilterRuleField.Hidden;
            if (condition.ReleaseYear?.Values?.Any() == true) return FilterRuleField.ReleaseYear;
            if (condition.Platform?.Ids?.Any() == true) return FilterRuleField.Platform;
            if (condition.Library?.Ids?.Any() == true) return FilterRuleField.Library;
            if (condition.Genre?.Ids?.Any() == true) return FilterRuleField.Genre;
            if (condition.Developer?.Ids?.Any() == true) return FilterRuleField.Developer;
            if (condition.Publisher?.Ids?.Any() == true) return FilterRuleField.Publisher;
            if (condition.Category?.Ids?.Any() == true) return FilterRuleField.Category;
            if (condition.Tag?.Ids?.Any() == true) return FilterRuleField.Tag;
            if (condition.Feature?.Ids?.Any() == true) return FilterRuleField.Feature;
            if (condition.PlayTime?.Values?.Any() == true) return FilterRuleField.PlayTime;
            if (condition.InstallSize?.Values?.Any() == true) return FilterRuleField.InstallSize;
            if (condition.CompletionStatuses?.Ids?.Any() == true) return FilterRuleField.CompletionStatuses;
            if (condition.Series?.Ids?.Any() == true) return FilterRuleField.Series;
            if (condition.Region?.Ids?.Any() == true) return FilterRuleField.Region;
            if (condition.Source?.Ids?.Any() == true) return FilterRuleField.Source;
            if (condition.AgeRating?.Ids?.Any() == true) return FilterRuleField.AgeRating;
            if (condition.UserScore?.Values?.Any() == true) return FilterRuleField.UserScore;
            if (condition.CommunityScore?.Values?.Any() == true) return FilterRuleField.CommunityScore;
            if (condition.CriticScore?.Values?.Any() == true) return FilterRuleField.CriticScore;
            if (condition.LastActivity?.Values?.Any() == true) return FilterRuleField.LastActivity;
            if (condition.RecentActivity?.Values?.Any() == true) return FilterRuleField.RecentActivity;
            if (condition.Added?.Values?.Any() == true) return FilterRuleField.Added;
            if (condition.Modified?.Values?.Any() == true) return FilterRuleField.Modified;
            return FilterRuleField.IsInstalled;
        }

        private void KeepOnlyRuleField(FilterPresetSettings condition, FilterRuleField field)
        {
            if (condition == null) return;
            foreach (var option in GetRuleFields())
            {
                if (option.Field == field) continue;
                switch (option.Field)
                {
                    case FilterRuleField.IsInstalled: condition.IsInstalled = false; break;
                    case FilterRuleField.IsUnInstalled: condition.IsUnInstalled = false; break;
                    case FilterRuleField.Favorite: condition.Favorite = false; break;
                    case FilterRuleField.Hidden: condition.Hidden = false; break;
                    case FilterRuleField.ReleaseYear: condition.ReleaseYear = null; break;
                    case FilterRuleField.Platform: condition.Platform = null; break;
                    case FilterRuleField.Library: condition.Library = null; break;
                    case FilterRuleField.Genre: condition.Genre = null; break;
                    case FilterRuleField.Developer: condition.Developer = null; break;
                    case FilterRuleField.Publisher: condition.Publisher = null; break;
                    case FilterRuleField.Category: condition.Category = null; break;
                    case FilterRuleField.Tag: condition.Tag = null; break;
                    case FilterRuleField.Feature: condition.Feature = null; break;
                    case FilterRuleField.PlayTime: condition.PlayTime = null; break;
                    case FilterRuleField.InstallSize: condition.InstallSize = null; break;
                    case FilterRuleField.CompletionStatuses: condition.CompletionStatuses = null; break;
                    case FilterRuleField.Series: condition.Series = null; break;
                    case FilterRuleField.Region: condition.Region = null; break;
                    case FilterRuleField.Source: condition.Source = null; break;
                    case FilterRuleField.AgeRating: condition.AgeRating = null; break;
                    case FilterRuleField.UserScore: condition.UserScore = null; break;
                    case FilterRuleField.CommunityScore: condition.CommunityScore = null; break;
                    case FilterRuleField.CriticScore: condition.CriticScore = null; break;
                    case FilterRuleField.LastActivity: condition.LastActivity = null; break;
                    case FilterRuleField.RecentActivity: condition.RecentActivity = null; break;
                    case FilterRuleField.Added: condition.Added = null; break;
                    case FilterRuleField.Modified: condition.Modified = null; break;
                }
            }
        }

        private static bool GetRuleBoolean(FilterPresetSettings condition, FilterRuleField field)
        {
            return field == FilterRuleField.IsInstalled ? condition.IsInstalled :
                field == FilterRuleField.IsUnInstalled ? condition.IsUnInstalled :
                field == FilterRuleField.Favorite ? condition.Favorite :
                field == FilterRuleField.Hidden ? condition.Hidden : condition.UseAndFilteringStyle;
        }

        private void SetRuleBoolean(FilterRule rule, FilterRuleField field, bool value)
        {
            if (field == FilterRuleField.IsInstalled) rule.Condition.IsInstalled = value;
            else if (field == FilterRuleField.IsUnInstalled) rule.Condition.IsUnInstalled = value;
            else if (field == FilterRuleField.Favorite) rule.Condition.Favorite = value;
            else if (field == FilterRuleField.Hidden) rule.Condition.Hidden = value;
            else rule.Condition.UseAndFilteringStyle = value;
            mainModel.AppSettings.Fullscreen.FilterSettings.OnFilterChanged(nameof(FilterSettings.Rule));
        }

        private void OpenRuleConditionEditor(FilterRule rule, RuleFieldOption field)
        {
            var settings = mainModel.AppSettings.Fullscreen.FilterSettings;
            editingRuleCondition = rule;
            preEditFilterSettings = settings.AsPresetSettings();
            settings.ApplyFilter(rule.Condition, true);
            mainModel.PropertyChanged += MainModel_PropertyChanged;
            mainModel.LoadSubFilterCommand.Execute(field.GameField);
        }

        private void MainModel_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(mainModel.SubFilterVisible) || mainModel.SubFilterVisible || editingRuleCondition == null)
            {
                return;
            }

            mainModel.PropertyChanged -= MainModel_PropertyChanged;
            var settings = mainModel.AppSettings.Fullscreen.FilterSettings;
            var edited = settings.AsPresetSettings();
            edited.Rule = null;
            editingRuleCondition.Condition = edited.GetClone();
            editingRuleCondition = null;
            suppressRuleEditorRefresh = true;
            settings.ApplyFilter(preEditFilterSettings, true);
            settings.OnFilterChanged(nameof(FilterSettings.Rule));
            suppressRuleEditorRefresh = false;
            preEditFilterSettings = null;
        }

        private static bool PruneEmptyGroups(FilterRule rule)
        {
            if (rule == null)
            {
                return false;
            }

            if (rule.Condition != null)
            {
                return rule.Children == null || rule.Children.Count == 0;
            }

            rule.Children?.RemoveAll(child => !PruneEmptyGroups(child));
            return rule.Children?.Count > 0;
        }

        private void AssignBoolFilter(string bindBased, string text)
        {
            var check = new CheckBoxEx();
            check.Content = ResourceProvider.GetString(text);
            check.SetResourceReference(CheckBoxEx.StyleProperty, "FilterPanelCheckBoxEx");
            BindingTools.SetBinding(
                check,
                ToggleButton.IsCheckedProperty,
                mainModel.AppSettings.Fullscreen.FilterSettings,
                bindBased,
                BindingMode.TwoWay,
                UpdateSourceTrigger.PropertyChanged);
            PanelItemsHost.Items.Add(check);
        }

        private void AssignFilter(GameField field, string bindBased, string text)
        {
            var button = new ButtonEx();
            button.Content = ResourceProvider.GetString(text);
            button.SetResourceReference(ButtonEx.StyleProperty, "FilterPanelNagivationButton");
            button.Command = mainModel.LoadSubFilterCommand;
            button.CommandParameter = field;
            BindingTools.SetBinding(
                button,
                ButtonBase.TagProperty,
                mainModel.AppSettings.Fullscreen.FilterSettings,
                $"{bindBased}.{nameof(IdItemFilterItemProperties.IsSet)}");
            PanelItemsHost.Items.Add(button);
        }
    }
}
