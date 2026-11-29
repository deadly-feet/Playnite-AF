using Playnite.Common;
using Playnite.Converters;
using Playnite.Database;
using Playnite.DesktopApp.ViewModels;
using Playnite.DesktopApp.Controls;
using Playnite.SDK;
using Playnite.SDK.Models;
using SdkModels = Playnite.SDK.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Collections.Specialized;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;

namespace Playnite.DesktopApp.Controls.Views
{
    [TemplatePart(Name = "PART_ButtonClear", Type = typeof(ButtonBase))]
    [TemplatePart(Name = "PART_ButtonClose", Type = typeof(ButtonBase))]
    [TemplatePart(Name = "PART_PanelItemsHost", Type = typeof(Panel))]
    [TemplatePart(Name = "PART_ButtonDeleteFilter", Type = typeof(ButtonBase))]
    [TemplatePart(Name = "PART_ButtonRenameFilter", Type = typeof(ButtonBase))]
    [TemplatePart(Name = "PART_ButtonSaveFilter", Type = typeof(ButtonBase))]
    [TemplatePart(Name = "PART_ComboFilterPresets", Type = typeof(ComboBox))]
    public class FilterPanel : Control
    {
        private readonly DesktopAppViewModel mainModel;
        private ButtonBase ButtonClear;
        private ButtonBase ButtonClose;
        private Panel PanelItemsHost;
        private ButtonBase ButtonDeleteFilter;
        private ButtonBase ButtonRenameFilter;
        private ButtonBase ButtonSaveFilter;
        private ComboBox ComboFilterPresets;
        private StackPanel ruleEditorPanel;
        private FilterSettings subscribedFilterSettings;
        private bool updatingRuleCondition;
        private readonly HashSet<int> collapsedRuleGroups = new HashSet<int>();

        static FilterPanel()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(FilterPanel), new FrameworkPropertyMetadata(typeof(FilterPanel)));
        }

        public FilterPanel() : this(DesktopApplication.Current?.MainModel)
        {
        }

        public FilterPanel(DesktopAppViewModel mainModel)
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

            PanelItemsHost = Template.FindName("PART_PanelItemsHost", this) as Panel;
            ButtonClear = Template.FindName("PART_ButtonClear", this) as ButtonBase;
            if (ButtonClear != null)
            {
                ButtonClear.Command = mainModel.ClearFiltersCommand;
            }

            ButtonClose = Template.FindName("PART_ButtonClose", this) as ButtonBase;
            if (ButtonClose != null)
            {
                ButtonClose.Command = mainModel.CloseFilterPanelCommand;
            }

            ButtonDeleteFilter = Template.FindName("PART_ButtonDeleteFilter", this) as ButtonBase;
            if (ButtonDeleteFilter != null)
            {
                BindingTools.SetBinding(ButtonDeleteFilter,
                    ButtonBase.CommandProperty,
                    mainModel,
                    nameof(mainModel.RemoveFilterPresetCommand));
                BindingTools.SetBinding(ButtonDeleteFilter,
                    ButtonBase.CommandParameterProperty,
                    mainModel,
                    nameof(mainModel.ActiveFilterPreset));
            }

            ButtonRenameFilter = Template.FindName("PART_ButtonRenameFilter", this) as ButtonBase;
            if (ButtonRenameFilter != null)
            {
                BindingTools.SetBinding(ButtonRenameFilter,
                    ButtonBase.CommandProperty,
                    mainModel,
                    nameof(mainModel.RenameFilterPresetCommand));
                BindingTools.SetBinding(ButtonRenameFilter,
                    ButtonBase.CommandParameterProperty,
                    mainModel,
                    nameof(mainModel.ActiveFilterPreset));
            }

            ButtonSaveFilter = Template.FindName("PART_ButtonSaveFilter", this) as ButtonBase;
            if (ButtonSaveFilter != null)
            {
                BindingTools.SetBinding(ButtonSaveFilter,
                    ButtonBase.CommandProperty,
                    mainModel,
                    nameof(mainModel.AddFilterPresetCommand));
            }

            ComboFilterPresets = Template.FindName("PART_ComboFilterPresets", this) as ComboBox;
            if (ComboFilterPresets != null)
            {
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
            }

            SetToggleFilter(nameof(FilterSettings.IsInstalled), nameof(DatabaseStats.Installed), LOC.GameIsInstalledTitle);
            SetToggleFilter(nameof(FilterSettings.IsUnInstalled), nameof(DatabaseStats.UnInstalled), LOC.GameIsUnInstalledTitle);
            SetToggleFilter(nameof(FilterSettings.Hidden), nameof(DatabaseStats.Hidden), LOC.GameHiddenTitle);
            SetToggleFilter(nameof(FilterSettings.Favorite), nameof(DatabaseStats.Favorite), LOC.GameFavoriteTitle);
            SetToggleFilterWithTooltip(nameof(FilterSettings.UseAndFilteringStyle), LOC.UseFilterStyleAndTitle, LOC.UseFilterStyleAndTooltip);

            SetLabelTag(nameof(FilterSettings.Platform), LOC.PlatformTitle);
            SetFilterSelectionBoxFilter(nameof(DatabaseFilter.Platforms), nameof(FilterSettings.Platform));

            SetLabelTag(nameof(FilterSettings.Library), LOC.Library);
            SetFilterSelectionBoxFilter(nameof(DatabaseFilter.Libraries), nameof(FilterSettings.Library), false);

            SetLabelTag(nameof(FilterSettings.Name), LOC.NameLabel, new StringNullOrEmptyToBoolConverter(), nameof(FilterSettings.Name));
            SetFilterSearchBoxFilter(nameof(FilterSettings.Name));

            SetLabelTag(nameof(FilterSettings.Genre), LOC.GenreLabel);
            SetFilterSelectionBoxFilter(nameof(DatabaseFilter.Genres), nameof(FilterSettings.Genre));

            SetLabelTag(nameof(FilterSettings.ReleaseYear), LOC.GameReleaseYearTitle);
            SetFilterStringSelectionBoxFilter(nameof(DatabaseFilter.ReleaseYears), nameof(FilterSettings.ReleaseYear));

            SetLabelTag(nameof(FilterSettings.Developer), LOC.DeveloperLabel);
            SetFilterSelectionBoxFilter(nameof(DatabaseFilter.Developers), nameof(FilterSettings.Developer));

            SetLabelTag(nameof(FilterSettings.Publisher), LOC.PublisherLabel);
            SetFilterSelectionBoxFilter(nameof(DatabaseFilter.Publishers), nameof(FilterSettings.Publisher));

            SetLabelTag(nameof(FilterSettings.Category), LOC.CategoryLabel);
            SetFilterSelectionBoxFilter(nameof(DatabaseFilter.Categories), nameof(FilterSettings.Category));

            SetLabelTag(nameof(FilterSettings.Tag), LOC.TagLabel);
            SetFilterSelectionBoxFilter(nameof(DatabaseFilter.Tags), nameof(FilterSettings.Tag));

            SetLabelTag(nameof(FilterSettings.Feature), LOC.FeatureLabel);
            SetFilterSelectionBoxFilter(nameof(DatabaseFilter.Features), nameof(FilterSettings.Feature));

            SetLabelTag(nameof(FilterSettings.PlayTime), LOC.TimePlayed);
            SetFilterEnumSelectionBoxFilter(nameof(FilterSettings.PlayTime), typeof(PlaytimeCategory));

            SetLabelTag(nameof(FilterSettings.InstallSize), LOC.InstallSizeLabel);
            SetFilterEnumSelectionBoxFilter(nameof(FilterSettings.InstallSize), typeof(InstallSizeGroup));

            SetLabelTag(nameof(FilterSettings.CompletionStatuses), LOC.CompletionStatus);
            SetFilterSelectionBoxFilter(nameof(DatabaseFilter.CompletionStatuses), nameof(FilterSettings.CompletionStatuses));

            SetLabelTag(nameof(FilterSettings.Series), LOC.SeriesLabel);
            SetFilterSelectionBoxFilter(nameof(DatabaseFilter.Series), nameof(FilterSettings.Series));

            SetLabelTag(nameof(FilterSettings.Region), LOC.RegionLabel);
            SetFilterSelectionBoxFilter(nameof(DatabaseFilter.Regions), nameof(FilterSettings.Region));

            SetLabelTag(nameof(FilterSettings.Source), LOC.SourceLabel);
            SetFilterSelectionBoxFilter(nameof(DatabaseFilter.Sources), nameof(FilterSettings.Source));

            SetLabelTag(nameof(FilterSettings.AgeRating), LOC.AgeRatingLabel);
            SetFilterSelectionBoxFilter(nameof(DatabaseFilter.AgeRatings), nameof(FilterSettings.AgeRating));

            SetLabelTag(nameof(FilterSettings.Version), LOC.VersionLabel, new StringNullOrEmptyToBoolConverter(), nameof(FilterSettings.Version));
            SetFilterSearchBoxFilter(nameof(FilterSettings.Version));

            SetLabelTag(nameof(FilterSettings.UserScore), LOC.UserScore);
            SetFilterEnumSelectionBoxFilter(nameof(FilterSettings.UserScore), typeof(ScoreGroup));

            SetLabelTag(nameof(FilterSettings.CommunityScore), LOC.CommunityScore);
            SetFilterEnumSelectionBoxFilter(nameof(FilterSettings.CommunityScore), typeof(ScoreGroup));

            SetLabelTag(nameof(FilterSettings.CriticScore), LOC.CriticScore);
            SetFilterEnumSelectionBoxFilter(nameof(FilterSettings.CriticScore), typeof(ScoreGroup));

            SetLabelTag(nameof(FilterSettings.LastActivity), LOC.GameLastActivityTitle);
            SetFilterEnumSelectionBoxFilter(nameof(FilterSettings.LastActivity), typeof(PastTimeSegment));

            SetLabelTag(nameof(FilterSettings.RecentActivity), LOC.RecentActivityLabel);
            SetFilterEnumSelectionBoxFilter(nameof(FilterSettings.RecentActivity), typeof(PastTimeSegment));

            SetLabelTag(nameof(FilterSettings.Added), LOC.DateAddedLabel);
            SetFilterEnumSelectionBoxFilter(nameof(FilterSettings.Added), typeof(PastTimeSegment));

            SetLabelTag(nameof(FilterSettings.Modified), LOC.DateModifiedLabel);
            SetFilterEnumSelectionBoxFilter(nameof(FilterSettings.Modified), typeof(PastTimeSegment));

            ruleEditorPanel = (StackPanel)CreateRuleEditor();
            PanelItemsHost.Children.Insert(0, ruleEditorPanel);
            subscribedFilterSettings = mainModel.AppSettings.FilterSettings;
            subscribedFilterSettings.FilterChanged += FilterSettings_FilterChanged;
            UpdateRuleModeVisibility();
        }

        private void FilterSettings_FilterChanged(object sender, FilterChangedEventArgs e)
        {
            if (updatingRuleCondition)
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

        private FrameworkElement CreateRuleEditor()
        {
            var settings = mainModel.AppSettings.FilterSettings;
            var panel = new StackPanel { Margin = new Thickness(8, 8, 6, 8) };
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
            RebuildRuleEditor(panel);
            return panel;
        }

        private void RebuildRuleEditor(StackPanel panel)
        {
            panel.Children.Clear();
            var root = mainModel.AppSettings.FilterSettings.Rule;
            if (root == null) return;
            EnsureIndependentGroups(root);
            var index = 0;
            foreach (var group in root.Children?.ToList() ?? new List<FilterRule>())
            {
                AppendRuleRows(panel, group, index++);
            }
            var add = new Button { Content = ResourceProvider.GetString(LOC.AdvancedFilterAddGroup), Margin = new Thickness(0, 6, 0, 0) };
            add.SetResourceReference(Button.StyleProperty, "AdvancedRuleButton");
            add.SetResourceReference(Control.ForegroundProperty, "TextBrush");
            add.Click += (sender, args) =>
            {
                root.Children.Add(new FilterRule { Condition = new SdkModels.FilterPresetSettings(), Field = FilterRuleField.None });
                mainModel.AppSettings.FilterSettings.OnFilterChanged(nameof(FilterSettings.Rule));
                RebuildRuleEditor(panel);
            };
            panel.Children.Add(add);
            UpdateRuleModeVisibility();
        }

        private void UpdateRuleModeVisibility()
        {
            if (PanelItemsHost == null || ruleEditorPanel == null)
            {
                return;
            }

            var active = true;
            foreach (UIElement element in PanelItemsHost.Children)
            {
                if (element != ruleEditorPanel)
                {
                    element.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
                }
            }
        }

        private void AppendRuleRows(Panel panel, FilterRule rule, int depth)
        {
            if (rule == null)
            {
                return;
            }

            var content = new StackPanel { Margin = new Thickness(0, 2, 0, 8) };
            var row = new Grid { Margin = new Thickness(0, 2, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var groupTitle = new TextBox
            {
                Text = rule.Name.IsNullOrEmpty() ? $"{ResourceProvider.GetString(LOC.AdvancedFilterGroup)} {depth + 1}" : rule.Name,
                Width = 135,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            groupTitle.SetResourceReference(Control.ForegroundProperty, "TextBrush");
            groupTitle.LostFocus += (sender, args) =>
            {
                var name = groupTitle.Text.Trim();
                if (name != rule.Name && !name.IsNullOrEmpty())
                {
                    rule.Name = name;
                    updatingRuleCondition = true;
                    mainModel.AppSettings.FilterSettings.OnFilterChanged(nameof(FilterSettings.Rule));
                    updatingRuleCondition = false;
                }
            };
            row.Children.Add(groupTitle);
            if (depth > 0)
            {
                var operation = new ComboBox { Width = 65, Margin = new Thickness(0, 0, 4, 0) };
                operation.SetResourceReference(ComboBox.StyleProperty, "AdvancedRuleComboBox");
                operation.SetResourceReference(Control.ForegroundProperty, "TextBrush");
                operation.Items.Add(new ComboBoxItem { Content = ResourceProvider.GetString(LOC.AdvancedFilterAnd), Tag = FilterRuleOperator.And });
                operation.Items.Add(new ComboBoxItem { Content = ResourceProvider.GetString(LOC.AdvancedFilterOr), Tag = FilterRuleOperator.Or });
                operation.SelectedItem = operation.Items.Cast<ComboBoxItem>().FirstOrDefault(item => (FilterRuleOperator)item.Tag == rule.Operator) ?? (ComboBoxItem)operation.Items[0];
                operation.SelectionChanged += (sender, args) =>
                {
                    if (operation.SelectedItem is ComboBoxItem selectedItem && selectedItem.Tag is FilterRuleOperator selected)
                    {
                        rule.Operator = selected;
                        mainModel.AppSettings.FilterSettings.OnFilterChanged(nameof(FilterSettings.Rule));
                    }
                };
                Grid.SetColumn(operation, 1);
                row.Children.Add(operation);
            }

            var remove = new Button { Content = ResourceProvider.GetString(LOC.AdvancedFilterRemove) };
            remove.SetResourceReference(Button.StyleProperty, "AdvancedRuleButton");
            remove.SetResourceReference(Control.ForegroundProperty, "TextBrush");
            Grid.SetColumn(remove, 2);
            remove.Click += (sender, args) =>
            {
                RemoveRule(mainModel.AppSettings.FilterSettings.Rule, rule);
                var removedIndex = depth;
                collapsedRuleGroups.RemoveWhere(index => index == removedIndex);
                var later = collapsedRuleGroups.Where(index => index > removedIndex).OrderBy(index => index).ToList();
                foreach (var index in later)
                {
                    collapsedRuleGroups.Remove(index);
                    collapsedRuleGroups.Add(index - 1);
                }
                mainModel.AppSettings.FilterSettings.OnFilterChanged(nameof(FilterSettings.Rule));
                RebuildRuleEditor(ruleEditorPanel);
            };
            row.Children.Add(remove);
            var settings = FilterSettings.FromSdkFilterSettings(rule.Condition?.GetClone());
            var fields = GetRuleFields();
            foreach (var option in fields)
            {
                var fieldRule = new FilterRule { Field = option.Field };
                var control = CreateConditionValueControl(fieldRule, settings);
                if (option.Field != FilterRuleField.IsInstalled && option.Field != FilterRuleField.IsUnInstalled && option.Field != FilterRuleField.Favorite && option.Field != FilterRuleField.Hidden && option.Field != FilterRuleField.UseAndFilteringStyle)
                {
                    var label = new Label { Content = option.Name };
                    label.SetResourceReference(Label.StyleProperty, "FilterPanelLabel");
                    label.SetResourceReference(Control.ForegroundProperty, "TextBrush");
                    content.Children.Add(label);
                }
                content.Children.Add(control);
                if (option.Field == FilterRuleField.UseAndFilteringStyle)
                {
                    var reverse = new CheckBox { Content = ResourceProvider.GetString(LOC.AdvancedFilterNot), IsChecked = rule.Negate };
                    reverse.SetResourceReference(CheckBox.StyleProperty, "AdvancedRuleCheckBox");
                    reverse.SetResourceReference(Control.ForegroundProperty, "TextBrush");
                    reverse.Checked += (sender, args) => SetRuleNegate(rule, true);
                    reverse.Unchecked += (sender, args) => SetRuleNegate(rule, false);
                    content.Children.Add(reverse);
                }
            }
            settings.FilterChanged += (sender, args) =>
            {
                rule.Condition = settings.AsPresetSettings().GetClone();
                updatingRuleCondition = true;
                mainModel.AppSettings.FilterSettings.OnFilterChanged(nameof(FilterSettings.Rule));
                updatingRuleCondition = false;
            };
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
            mainModel.AppSettings.FilterSettings.OnFilterChanged(nameof(FilterSettings.Rule));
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
                group.Condition = group.Condition?.GetClone() ?? new SdkModels.FilterPresetSettings();
            }
        }

        private static void NormalizeGroupOperators(FilterSettings settings)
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

        private sealed class RuleFieldOption
        {
            public FilterRuleField Field { get; set; }
            public string Name { get; set; }
        }

        private List<RuleFieldOption> GetRuleFields()
        {
            var options = new (FilterRuleField Field, string Label)[]
            {
                (FilterRuleField.IsInstalled, LOC.GameIsInstalledTitle), (FilterRuleField.IsUnInstalled, LOC.GameIsUnInstalledTitle),
                (FilterRuleField.Favorite, LOC.GameFavoriteTitle), (FilterRuleField.Hidden, LOC.GameHiddenTitle), (FilterRuleField.UseAndFilteringStyle, LOC.UseFilterStyleAndTitle),
                (FilterRuleField.Name, LOC.NameLabel), (FilterRuleField.Version, LOC.VersionLabel), (FilterRuleField.ReleaseYear, LOC.GameReleaseYearTitle),
                (FilterRuleField.Platform, LOC.PlatformTitle), (FilterRuleField.Library, LOC.Library), (FilterRuleField.Genre, LOC.GenreLabel),
                (FilterRuleField.Developer, LOC.DeveloperLabel), (FilterRuleField.Publisher, LOC.PublisherLabel),
                (FilterRuleField.Category, LOC.CategoryLabel), (FilterRuleField.Tag, LOC.TagLabel), (FilterRuleField.Feature, LOC.FeatureLabel),
                (FilterRuleField.PlayTime, LOC.TimePlayed), (FilterRuleField.InstallSize, LOC.InstallSizeLabel),
                (FilterRuleField.CompletionStatuses, LOC.CompletionStatus), (FilterRuleField.Series, LOC.SeriesLabel),
                (FilterRuleField.Region, LOC.RegionLabel), (FilterRuleField.Source, LOC.SourceLabel), (FilterRuleField.AgeRating, LOC.AgeRatingLabel),
                (FilterRuleField.UserScore, LOC.UserScore), (FilterRuleField.CommunityScore, LOC.CommunityScore),
                (FilterRuleField.CriticScore, LOC.CriticScore), (FilterRuleField.LastActivity, LOC.GameLastActivityTitle),
                (FilterRuleField.RecentActivity, LOC.RecentActivityLabel), (FilterRuleField.Added, LOC.DateAddedLabel),
                (FilterRuleField.Modified, LOC.DateModifiedLabel)
            };
            return options.Select(item => new RuleFieldOption { Field = item.Field, Name = ResourceProvider.GetString(item.Label) }).ToList();
        }

        private static FilterRuleField InferRuleField(SdkModels.FilterPresetSettings condition)
        {
            if (condition == null) return FilterRuleField.Name;
            if (condition.IsInstalled) return FilterRuleField.IsInstalled;
            if (condition.IsUnInstalled) return FilterRuleField.IsUnInstalled;
            if (condition.Favorite) return FilterRuleField.Favorite;
            if (condition.Hidden) return FilterRuleField.Hidden;
            if (!condition.Name.IsNullOrEmpty()) return FilterRuleField.Name;
            if (!condition.Version.IsNullOrEmpty()) return FilterRuleField.Version;
            if (condition.Platform?.Ids?.Any() == true) return FilterRuleField.Platform;
            if (condition.Library?.Ids?.Any() == true) return FilterRuleField.Library;
            if (condition.Genre?.Ids?.Any() == true) return FilterRuleField.Genre;
            if (condition.ReleaseYear?.Values?.Any() == true) return FilterRuleField.ReleaseYear;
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
            return FilterRuleField.Name;
        }

        private static void KeepOnlyRuleField(SdkModels.FilterPresetSettings condition, FilterRuleField field)
        {
            var source = condition?.GetClone();
            if (condition == null || source == null) return;
            condition.IsInstalled = field == FilterRuleField.IsInstalled && source.IsInstalled;
            condition.IsUnInstalled = field == FilterRuleField.IsUnInstalled && source.IsUnInstalled;
            condition.Favorite = field == FilterRuleField.Favorite && source.Favorite;
            condition.Hidden = field == FilterRuleField.Hidden && source.Hidden;
            condition.Name = field == FilterRuleField.Name ? source.Name : null;
            condition.Version = field == FilterRuleField.Version ? source.Version : null;
            condition.ReleaseYear = field == FilterRuleField.ReleaseYear ? source.ReleaseYear : null;
            condition.Platform = field == FilterRuleField.Platform ? source.Platform : null;
            condition.Library = field == FilterRuleField.Library ? source.Library : null;
            condition.Genre = field == FilterRuleField.Genre ? source.Genre : null;
            condition.Developer = field == FilterRuleField.Developer ? source.Developer : null;
            condition.Publisher = field == FilterRuleField.Publisher ? source.Publisher : null;
            condition.Category = field == FilterRuleField.Category ? source.Category : null;
            condition.Tag = field == FilterRuleField.Tag ? source.Tag : null;
            condition.Feature = field == FilterRuleField.Feature ? source.Feature : null;
            condition.PlayTime = field == FilterRuleField.PlayTime ? source.PlayTime : null;
            condition.InstallSize = field == FilterRuleField.InstallSize ? source.InstallSize : null;
            condition.CompletionStatuses = field == FilterRuleField.CompletionStatuses ? source.CompletionStatuses : null;
            condition.Series = field == FilterRuleField.Series ? source.Series : null;
            condition.Region = field == FilterRuleField.Region ? source.Region : null;
            condition.Source = field == FilterRuleField.Source ? source.Source : null;
            condition.AgeRating = field == FilterRuleField.AgeRating ? source.AgeRating : null;
            condition.UserScore = field == FilterRuleField.UserScore ? source.UserScore : null;
            condition.CommunityScore = field == FilterRuleField.CommunityScore ? source.CommunityScore : null;
            condition.CriticScore = field == FilterRuleField.CriticScore ? source.CriticScore : null;
            condition.LastActivity = field == FilterRuleField.LastActivity ? source.LastActivity : null;
            condition.RecentActivity = field == FilterRuleField.RecentActivity ? source.RecentActivity : null;
            condition.Added = field == FilterRuleField.Added ? source.Added : null;
            condition.Modified = field == FilterRuleField.Modified ? source.Modified : null;
        }

        private FrameworkElement CreateConditionValueControl(FilterRule rule, FilterSettings settings)
        {
            if (settings == null) return null;
            var field = rule.Field;
            if (field == FilterRuleField.IsInstalled || field == FilterRuleField.IsUnInstalled || field == FilterRuleField.Favorite || field == FilterRuleField.Hidden || field == FilterRuleField.UseAndFilteringStyle)
            {
                var check = new CheckBox { Content = GetRuleFields().First(item => item.Field == field).Name };
                check.SetResourceReference(CheckBox.StyleProperty, "FilterPanelCheckBox");
                check.SetResourceReference(Control.ForegroundProperty, "TextBrush");
                var property = field == FilterRuleField.UseAndFilteringStyle ? nameof(FilterSettings.UseAndFilteringStyle) : field.ToString();
                BindingTools.SetBinding(check, ToggleButton.IsCheckedProperty, settings, property, BindingMode.TwoWay);
                return check;
            }
            if (field == FilterRuleField.Name || field == FilterRuleField.Version)
            {
                var search = new SearchBox();
                search.SetResourceReference(SearchBox.StyleProperty, "FilterPanelFilterSearchBox");
                BindingTools.SetBinding(search, SearchBox.TextProperty, settings, field.ToString(), BindingMode.TwoWay, delay: 100);
                return search;
            }
            var idFields = new Dictionary<FilterRuleField, (string List, string Property)>
            {
                [FilterRuleField.Platform] = (nameof(DatabaseFilter.Platforms), nameof(FilterSettings.Platform)),
                [FilterRuleField.Library] = (nameof(DatabaseFilter.Libraries), nameof(FilterSettings.Library)),
                [FilterRuleField.Genre] = (nameof(DatabaseFilter.Genres), nameof(FilterSettings.Genre)),
                [FilterRuleField.Developer] = (nameof(DatabaseFilter.Developers), nameof(FilterSettings.Developer)),
                [FilterRuleField.Publisher] = (nameof(DatabaseFilter.Publishers), nameof(FilterSettings.Publisher)),
                [FilterRuleField.Category] = (nameof(DatabaseFilter.Categories), nameof(FilterSettings.Category)),
                [FilterRuleField.Tag] = (nameof(DatabaseFilter.Tags), nameof(FilterSettings.Tag)),
                [FilterRuleField.Feature] = (nameof(DatabaseFilter.Features), nameof(FilterSettings.Feature)),
                [FilterRuleField.CompletionStatuses] = (nameof(DatabaseFilter.CompletionStatuses), nameof(FilterSettings.CompletionStatuses)),
                [FilterRuleField.Series] = (nameof(DatabaseFilter.Series), nameof(FilterSettings.Series)),
                [FilterRuleField.Region] = (nameof(DatabaseFilter.Regions), nameof(FilterSettings.Region)),
                [FilterRuleField.Source] = (nameof(DatabaseFilter.Sources), nameof(FilterSettings.Source)),
                [FilterRuleField.AgeRating] = (nameof(DatabaseFilter.AgeRatings), nameof(FilterSettings.AgeRating))
            };
            if (idFields.TryGetValue(field, out var idField))
            {
                var selector = new FilterSelectionBox { IsFullTextEnabled = true };
                selector.SetResourceReference(FilterSelectionBox.StyleProperty, "FilterPanelFilterSelectionBox");
                selector.ItemsList = CreateIndependentIdFilterList(idField.List, selector);
                BindingTools.SetBinding(selector, FilterSelectionBox.FilterPropertiesProperty, settings, idField.Property, BindingMode.TwoWay);
                return selector;
            }
            if (field == FilterRuleField.ReleaseYear)
            {
                var selector = new FilterStringSelectionBox();
                selector.SetResourceReference(FilterStringSelectionBox.StyleProperty, "FilterPanelFilterStringSelectionBox");
                var source = mainModel.DatabaseFilters.ReleaseYears;
                var items = new SelectableObjectList<NamedObject<string>>(source.Select(item => item.Item));
                selector.ItemsList = items;
                NotifyCollectionChangedEventHandler refreshItems = (sender, args) =>
                    items.SetItems(source.Select(item => item.Item), items.GetSelectedItems());
                TrackFilterListChanges(selector, source, refreshItems);
                BindingTools.SetBinding(selector, FilterStringSelectionBox.FilterPropertiesProperty, settings, nameof(FilterSettings.ReleaseYear), BindingMode.TwoWay);
                return selector;
            }
            var enums = new Dictionary<FilterRuleField, (string Property, Type Type)>
            {
                [FilterRuleField.PlayTime] = (nameof(FilterSettings.PlayTime), typeof(PlaytimeCategory)),
                [FilterRuleField.InstallSize] = (nameof(FilterSettings.InstallSize), typeof(InstallSizeGroup)),
                [FilterRuleField.UserScore] = (nameof(FilterSettings.UserScore), typeof(ScoreGroup)),
                [FilterRuleField.CommunityScore] = (nameof(FilterSettings.CommunityScore), typeof(ScoreGroup)),
                [FilterRuleField.CriticScore] = (nameof(FilterSettings.CriticScore), typeof(ScoreGroup)),
                [FilterRuleField.LastActivity] = (nameof(FilterSettings.LastActivity), typeof(PastTimeSegment)),
                [FilterRuleField.RecentActivity] = (nameof(FilterSettings.RecentActivity), typeof(PastTimeSegment)),
                [FilterRuleField.Added] = (nameof(FilterSettings.Added), typeof(PastTimeSegment)),
                [FilterRuleField.Modified] = (nameof(FilterSettings.Modified), typeof(PastTimeSegment))
            };
            if (enums.TryGetValue(field, out var enumField))
            {
                var selector = new FilterEnumSelectionBox { EnumType = enumField.Type };
                selector.SetResourceReference(FilterEnumSelectionBox.StyleProperty, "FilterPanelFilterEnumSelectionBox");
                BindingTools.SetBinding(selector, FilterEnumSelectionBox.FilterPropertiesProperty, settings, enumField.Property, BindingMode.TwoWay);
                return selector;
            }
            return null;
        }

        private SelectableIdItemList CreateIndependentIdFilterList(string listName, FrameworkElement control)
        {
            var source = typeof(DatabaseFilter).GetProperty(listName)?.GetValue(mainModel.DatabaseFilters) as SelectableIdItemList;
            if (source is SelectableDbItemList databaseItems)
            {
                var items = new SelectableDbItemList(databaseItems.Select(item => item.Item));
                NotifyCollectionChangedEventHandler refreshItems = (sender, args) =>
                    items.SetItems(databaseItems.Select(item => item.Item), items.GetSelectedIds());
                TrackFilterListChanges(control, databaseItems, refreshItems);
                return items;
            }

            if (source is SelectableLibraryPluginList libraryItems)
            {
                return new SelectableLibraryPluginList(libraryItems.Select(item => item.Item));
            }

            return null;
        }

        private static void TrackFilterListChanges(FrameworkElement control, INotifyCollectionChanged source, NotifyCollectionChangedEventHandler handler)
        {
            var subscribed = false;
            control.Loaded += (sender, args) =>
            {
                if (!subscribed)
                {
                    source.CollectionChanged += handler;
                    subscribed = true;
                }
            };
            control.Unloaded += (sender, args) =>
            {
                if (subscribed)
                {
                    source.CollectionChanged -= handler;
                    subscribed = false;
                }
            };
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

        private void SetToggleFilterWithTooltip(string binding, string text, string tooltip)
        {
            var elem = new CheckBox();
            elem.SetResourceReference(CheckBox.StyleProperty, "FilterPanelCheckBox");
            BindingTools.SetBinding(elem,
                ToggleButton.IsCheckedProperty,
                mainModel.AppSettings.FilterSettings,
                binding,
                BindingMode.TwoWay);
            elem.Content = ResourceProvider.GetString(text);
            elem.ToolTip = ResourceProvider.GetString(tooltip);
            PanelItemsHost.Children.Add(elem);
        }

        private void SetToggleFilter(string binding, string countBinding, string text)
        {
            var elem = new CheckBox();
            elem.SetResourceReference(CheckBox.StyleProperty, "FilterPanelCheckBox");
            BindingTools.SetBinding(elem,
                ToggleButton.IsCheckedProperty,
                mainModel.AppSettings.FilterSettings,
                binding,
                BindingMode.TwoWay);
            BindingTools.SetBinding(elem,
                ContentControl.ContentProperty,
                mainModel.GamesStats,
                countBinding);
            elem.ContentStringFormat = ResourceProvider.GetString(text) + " ({0})";
            PanelItemsHost.Children.Add(elem);
        }

        private void SetLabelTag(string binding, string text, IValueConverter converter = null, string bindingName = null)
        {
            if (PanelItemsHost == null)
            {
                return;
            }

            var elem = new Label();
            elem.SetResourceReference(Label.StyleProperty, "FilterPanelLabel");
            BindingTools.SetBinding(elem,
                FrameworkElement.TagProperty,
                mainModel.AppSettings.FilterSettings,
                bindingName ?? $"{binding}.{nameof(IdItemFilterItemProperties.IsSet)}",
                fallBackValue: false,
                converter: converter);
            elem.Content = ResourceProvider.GetString(text);
            PanelItemsHost.Children.Add(elem);
        }

        private void SetFilterSearchBoxFilter(string filterBinding)
        {
            if (PanelItemsHost == null)
            {
                return;
            }

            var elem = new SearchBox();
            elem.SetResourceReference(SearchBox.StyleProperty, "FilterPanelFilterSearchBox");
            BindingTools.SetBinding(elem,
                SearchBox.TextProperty,
                mainModel.AppSettings.FilterSettings,
                filterBinding,
                BindingMode.TwoWay,
                delay: 100);
            PanelItemsHost.Children.Add(elem);
        }

        private void SetFilterSelectionBoxFilter(string listBinding, string filterBinding, bool isFullext = true)
        {
            if (PanelItemsHost == null)
            {
                return;
            }

            var elem = new FilterSelectionBox();
            elem.SetResourceReference(FilterSelectionBox.StyleProperty, "FilterPanelFilterSelectionBox");
            BindingTools.SetBinding(elem,
                FilterSelectionBox.ItemsListProperty,
                mainModel.DatabaseFilters,
                listBinding);
            BindingTools.SetBinding(elem,
                FilterSelectionBox.FilterPropertiesProperty,
                mainModel.AppSettings.FilterSettings,
                filterBinding,
                BindingMode.TwoWay);
            elem.IsFullTextEnabled = isFullext;
            PanelItemsHost.Children.Add(elem);
        }

        private void SetFilterEnumSelectionBoxFilter(string filterBinding, Type enumType)
        {
            if (PanelItemsHost == null)
            {
                return;
            }

            var elem = new FilterEnumSelectionBox();
            elem.SetResourceReference(FilterEnumSelectionBox.StyleProperty, "FilterPanelFilterEnumSelectionBox");
            elem.EnumType = enumType;
            BindingTools.SetBinding(elem,
                FilterEnumSelectionBox.FilterPropertiesProperty,
                mainModel.AppSettings.FilterSettings,
                filterBinding,
                BindingMode.TwoWay);
            PanelItemsHost.Children.Add(elem);
        }

        private void SetFilterStringSelectionBoxFilter(string listBinding, string filterBinding)
        {
            if (PanelItemsHost == null)
            {
                return;
            }

            var elem = new FilterStringSelectionBox();
            elem.SetResourceReference(FilterStringSelectionBox.StyleProperty, "FilterPanelFilterStringSelectionBox");
            BindingTools.SetBinding(elem,
                FilterStringSelectionBox.ItemsListProperty,
                mainModel.DatabaseFilters,
                listBinding);
            BindingTools.SetBinding(elem,
                FilterStringSelectionBox.FilterPropertiesProperty,
                mainModel.AppSettings.FilterSettings,
                filterBinding,
                BindingMode.TwoWay);
            PanelItemsHost.Children.Add(elem);
        }
    }
}
