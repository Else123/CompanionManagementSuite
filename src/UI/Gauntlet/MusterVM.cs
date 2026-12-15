using System;
using System.Collections.Generic;
using CompanionSuite.Allowance;
using CompanionSuite.Diagnostics;
using CompanionSuite.Integration;
using CompanionSuite.Muster;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace CompanionSuite.UI.Gauntlet
{
    /// <summary>
    /// Data source of the per-leader Muster window. Edits a working copy of the plan; nothing is stored
    /// until Done. The allowance block is read-only and never creates an account (viewing is free).
    /// </summary>
    public sealed class MusterVM : ViewModel
    {
        private readonly Hero _leader;
        private readonly MusterService _service;
        private readonly MusterPlanner _planner;
        private readonly Action _onClose;
        private readonly MusterRowHints _rowHints = new MusterRowHints();
        private readonly IReadOnlyList<string> _cultureIds;
        private readonly IReadOnlyDictionary<string, int> _partyCounts;

        // Working targets for every troop id touched in this session, so switching the culture back and
        // forth does not lose edits. Only troops of the shown culture are stored on Done.
        private readonly Dictionary<string, int> _targets = new Dictionary<string, int>(StringComparer.Ordinal);

        // The plan as stored when the window opened (unknown troop ids kept), null if none. Done merges back the
        // targets of troops the current tree does not know, so a mod that is not loaded now loses nothing.
        private MusterPlan _storedPlan;

        // Set by any real edit (stepper, preset load, culture switch). Done without an edit is Cancel.
        private bool _dirty;

        private IReadOnlyList<MusterPreset> _presets = new List<MusterPreset>();
        private int _cultureIndex;
        private int _presetIndex;
        private MBBindingList<MusterTroopRowVM> _rows = new MBBindingList<MusterTroopRowVM>();
        private MBBindingList<CompositionBarVM> _compositionBars = new MBBindingList<CompositionBarVM>();
        private string _cultureNameText = string.Empty;
        private string _summaryText = string.Empty;
        private string _presetNameText = string.Empty;
        private bool _hasRows;
        private bool _hasPresets;
        private bool _canSavePreset;

        public MusterVM(Hero leader, Action onClose)
        {
            _leader = leader;
            _onClose = onClose;
            _service = SuiteServices.MusterService;
            _planner = new MusterPlanner(_service.Tree);
            _cultureIds = _service.CultureIds;
            _partyCounts = _service.GetPartyCounts(leader);

            _rowHints.Target = new HintViewModel(new TextObject(
                "{=CMS_Muster_HintTarget}How many troops of this type the leader should keep in the party (0 to 9999). 0 means this type is not planned."));
            _rowHints.Bar = new HintViewModel(new TextObject(
                "{=CMS_Muster_HintBar}Troops in the party now compared with the target."));
            HintAllowance = new HintViewModel(new TextObject(
                "{=CMS_Muster_HintAllowance}Gold the leader may spend on gear. Change it in Clan > Parties."));
            HintCulture = new HintViewModel(new TextObject(
                "{=CMS_Muster_HintCulture}The culture whose troop tree is shown. The plan is stored for one culture."));
            HintComposition = new HintViewModel(new TextObject(
                "{=CMS_Muster_HintComposition}Share of each troop class: what your targets add up to compared with the party now."));
            HintPresets = new HintViewModel(new TextObject(
                "{=CMS_Muster_HintPresets}Presets are stored outside your saves and can be used for any leader."));
            HintLoad = new HintViewModel(new TextObject(
                "{=CMS_Muster_HintLoad}Replace the targets in this window with the chosen preset."));
            HintSaveNew = new HintViewModel(new TextObject(
                "{=CMS_Muster_HintSaveNew}Store the targets in this window as a preset under a name you choose."));
            HintDelete = new HintViewModel(new TextObject(
                "{=CMS_Muster_HintDelete}Remove the chosen preset for good. You will be asked first."));
            HintDone = new HintViewModel(new TextObject(
                "{=CMS_Muster_HintDone}Store this plan for the leader. A plan without targets is removed."));
            HintCancel = new HintViewModel(new TextObject(
                "{=CMS_Muster_HintCancel}Close the window and drop your changes."));
            HintClose = new HintViewModel(new TextObject(
                "{=CMS_Muster_HintClose}Close the window and drop your changes."));

            TitleText = new TextObject("{=CMS_Muster_Title}Muster plan: {LEADER}")
                .SetTextVariable("LEADER", leader != null && leader.Name != null ? leader.Name.ToString() : string.Empty)
                .ToString();
            SubtitleText = new TextObject("{=CMS_Muster_Subtitle}Troop composition this leader works towards when recruiting and upgrading.").ToString();
            AllowanceHeaderText = new TextObject("{=CMS_Muster_SectionAllowance}Shopping allowance").ToString();
            CultureHeaderText = new TextObject("{=CMS_Muster_SectionCulture}Troop culture").ToString();
            CompositionHeaderText = new TextObject("{=CMS_Muster_SectionComposition}Composition").ToString();
            PresetsHeaderText = new TextObject("{=CMS_Muster_SectionPresets}Presets").ToString();
            ColumnTroopText = new TextObject("{=CMS_Muster_ColTroop}Troop").ToString();
            ColumnTierText = new TextObject("{=CMS_Muster_ColTier}Tier").ToString();
            ColumnClassText = new TextObject("{=CMS_Muster_ColClass}Class").ToString();
            ColumnPartyText = new TextObject("{=CMS_Muster_ColParty}In party").ToString();
            ColumnTargetText = new TextObject("{=CMS_Muster_ColTarget}Target").ToString();
            ColumnProgressText = new TextObject("{=CMS_Muster_ColProgress}Party / target").ToString();
            LegendTargetText = new TextObject("{=CMS_Muster_LegendTarget}Target").ToString();
            LegendCurrentText = new TextObject("{=CMS_Muster_LegendCurrent}In party now").ToString();
            EmptyText = new TextObject("{=CMS_Muster_Empty}No troop tree is available for this culture.").ToString();
            LoadText = new TextObject("{=CMS_Muster_ButtonLoad}Load").ToString();
            SaveNewText = new TextObject("{=CMS_Muster_ButtonSaveNew}Save as new").ToString();
            DeleteText = new TextObject("{=CMS_Muster_ButtonDelete}Delete").ToString();
            DoneText = new TextObject("{=CMS_Muster_ButtonDone}Done").ToString();
            CancelText = new TextObject("{=CMS_Muster_ButtonCancel}Cancel").ToString();

            foreach (TroopClass troopClass in Enum.GetValues(typeof(TroopClass)))
            {
                _compositionBars.Add(new CompositionBarVM(ClassName(troopClass)));
            }

            BuildAllowance();
            LoadStoredPlan();
            ReloadPresets(null);
            RebuildRows();
        }

        [DataSourceProperty]
        public string TitleText { get; }

        [DataSourceProperty]
        public string SubtitleText { get; }

        [DataSourceProperty]
        public string AllowanceHeaderText { get; }

        [DataSourceProperty]
        public string CultureHeaderText { get; }

        [DataSourceProperty]
        public string CompositionHeaderText { get; }

        [DataSourceProperty]
        public string PresetsHeaderText { get; }

        [DataSourceProperty]
        public string ColumnTroopText { get; }

        [DataSourceProperty]
        public string ColumnTierText { get; }

        [DataSourceProperty]
        public string ColumnClassText { get; }

        [DataSourceProperty]
        public string ColumnPartyText { get; }

        [DataSourceProperty]
        public string ColumnTargetText { get; }

        [DataSourceProperty]
        public string ColumnProgressText { get; }

        [DataSourceProperty]
        public string LegendTargetText { get; }

        [DataSourceProperty]
        public string LegendCurrentText { get; }

        [DataSourceProperty]
        public string EmptyText { get; }

        [DataSourceProperty]
        public string LoadText { get; }

        [DataSourceProperty]
        public string SaveNewText { get; }

        [DataSourceProperty]
        public string DeleteText { get; }

        [DataSourceProperty]
        public string DoneText { get; }

        [DataSourceProperty]
        public string CancelText { get; }

        // Allowance block (read-only).

        /// <summary>True when the leader has an allowance account; false shows <see cref="AllowanceNoneText"/>.</summary>
        [DataSourceProperty]
        public bool HasAllowance { get; private set; }

        [DataSourceProperty]
        public bool HasNoAllowance
        {
            get { return !HasAllowance; }
        }

        [DataSourceProperty]
        public string AllowanceNoneText { get; private set; }

        [DataSourceProperty]
        public string AllowanceAmountText { get; private set; }

        [DataSourceProperty]
        public string AllowanceBalanceText { get; private set; }

        [DataSourceProperty]
        public string AllowanceShopsText { get; private set; }

        // Culture switch.

        [DataSourceProperty]
        public string CultureNameText
        {
            get { return _cultureNameText; }
            private set
            {
                if (value != _cultureNameText)
                {
                    _cultureNameText = value;
                    OnPropertyChangedWithValue(value, nameof(CultureNameText));
                }
            }
        }

        // Troop table.

        [DataSourceProperty]
        public MBBindingList<MusterTroopRowVM> Rows
        {
            get { return _rows; }
            private set
            {
                if (value != _rows)
                {
                    _rows = value;
                    OnPropertyChangedWithValue(value, nameof(Rows));
                }
            }
        }

        [DataSourceProperty]
        public bool HasRows
        {
            get { return _hasRows; }
            private set
            {
                if (value != _hasRows)
                {
                    _hasRows = value;
                    OnPropertyChangedWithValue(value, nameof(HasRows));
                    OnPropertyChangedWithValue(!value, nameof(HasNoRows));
                }
            }
        }

        [DataSourceProperty]
        public bool HasNoRows
        {
            get { return !_hasRows; }
        }

        [DataSourceProperty]
        public string SummaryText
        {
            get { return _summaryText; }
            private set
            {
                if (value != _summaryText)
                {
                    _summaryText = value;
                    OnPropertyChangedWithValue(value, nameof(SummaryText));
                }
            }
        }

        [DataSourceProperty]
        public MBBindingList<CompositionBarVM> CompositionBars
        {
            get { return _compositionBars; }
        }

        // Presets.

        [DataSourceProperty]
        public string PresetNameText
        {
            get { return _presetNameText; }
            private set
            {
                if (value != _presetNameText)
                {
                    _presetNameText = value;
                    OnPropertyChangedWithValue(value, nameof(PresetNameText));
                }
            }
        }

        [DataSourceProperty]
        public bool HasPresets
        {
            get { return _hasPresets; }
            private set
            {
                if (value != _hasPresets)
                {
                    _hasPresets = value;
                    OnPropertyChangedWithValue(value, nameof(HasPresets));
                }
            }
        }

        /// <summary>Save as new needs at least one target; an empty plan has nothing worth a preset.</summary>
        [DataSourceProperty]
        public bool CanSavePreset
        {
            get { return _canSavePreset; }
            private set
            {
                if (value != _canSavePreset)
                {
                    _canSavePreset = value;
                    OnPropertyChangedWithValue(value, nameof(CanSavePreset));
                }
            }
        }

        // Hints.

        [DataSourceProperty]
        public HintViewModel HintAllowance { get; }

        [DataSourceProperty]
        public HintViewModel HintCulture { get; }

        [DataSourceProperty]
        public HintViewModel HintComposition { get; }

        [DataSourceProperty]
        public HintViewModel HintPresets { get; }

        [DataSourceProperty]
        public HintViewModel HintLoad { get; }

        [DataSourceProperty]
        public HintViewModel HintSaveNew { get; }

        [DataSourceProperty]
        public HintViewModel HintDelete { get; }

        [DataSourceProperty]
        public HintViewModel HintDone { get; }

        [DataSourceProperty]
        public HintViewModel HintCancel { get; }

        [DataSourceProperty]
        public HintViewModel HintClose { get; }

        /// <summary>Id of the culture currently shown; empty when there is none.</summary>
        public string CurrentCultureId
        {
            get { return _cultureIndex >= 0 && _cultureIndex < _cultureIds.Count ? _cultureIds[_cultureIndex] : string.Empty; }
        }

        // Commands.

        public void ExecuteNextCulture()
        {
            StepCulture(1);
        }

        public void ExecutePreviousCulture()
        {
            StepCulture(-1);
        }

        public void ExecuteNextPreset()
        {
            StepPreset(1);
        }

        public void ExecutePreviousPreset()
        {
            StepPreset(-1);
        }

        /// <summary>
        /// Replaces the working targets with the chosen preset and shows its culture. A preset of a culture that is
        /// not available here changes nothing (current culture and targets stay) and says so.
        /// </summary>
        public void ExecuteLoadPreset()
        {
            if (_presetIndex < 0 || _presetIndex >= _presets.Count)
            {
                return;
            }

            MusterPlan plan = _presets[_presetIndex].Plan;
            int index = IndexOfCulture(plan.CultureId);
            if (index < 0)
            {
                ShowFailure(new TextObject("{=CMS_Muster_MsgPresetCultureMissing}This preset belongs to a culture that is not available. Nothing was loaded.").ToString());
                return;
            }

            _targets.Clear();
            foreach (KeyValuePair<string, int> target in plan.Targets)
            {
                _targets[target.Key] = target.Value;
            }

            _cultureIndex = index;
            _dirty = true;
            RebuildRows();
        }

        /// <summary>Asks for a name through the vanilla text inquiry, then stores the current plan as a preset.</summary>
        public void ExecuteSavePresetAs()
        {
            if (!CanSavePreset)
            {
                return;
            }

            InformationManager.ShowTextInquiry(new TextInquiryData(
                new TextObject("{=CMS_Muster_InquirySaveTitle}Save preset").ToString(),
                new TextObject("{=CMS_Muster_InquirySaveText}Name for the new preset:").ToString(),
                true,
                true,
                new TextObject("{=CMS_Muster_InquirySaveConfirm}Save").ToString(),
                CancelText,
                SavePresetNamed,
                null,
                false,
                name => new Tuple<bool, string>(!string.IsNullOrWhiteSpace(name), string.Empty)));
        }

        /// <summary>Asks for confirmation through the vanilla inquiry, then deletes the chosen preset.</summary>
        public void ExecuteDeletePreset()
        {
            if (_presetIndex < 0 || _presetIndex >= _presets.Count)
            {
                return;
            }

            string name = _presets[_presetIndex].Name;
            InformationManager.ShowInquiry(new InquiryData(
                new TextObject("{=CMS_Muster_InquiryDeleteTitle}Delete preset").ToString(),
                new TextObject("{=CMS_Muster_InquiryDeleteText}Delete the preset {NAME}? This cannot be undone.")
                    .SetTextVariable("NAME", name)
                    .ToString(),
                true,
                true,
                DeleteText,
                CancelText,
                () => DeletePresetNamed(name),
                null));
        }

        /// <summary>
        /// Stores the plan (an empty plan removes the stored one) and closes the window. Without an edit, or without a
        /// troop table to edit, nothing is written (same as Cancel). Targets of the stored plan for troops this
        /// session's tree does not know are kept when the plan is for the same culture. If the leader can no longer
        /// take a plan the player is told; the window closes either way.
        /// </summary>
        public void ExecuteDone()
        {
            if (!_dirty || !HasRows)
            {
                ExecuteCancel();
                return;
            }

            MusterPlan plan = MusterPlanCodec.KeepUnknownTargets(BuildPlan(), _storedPlan, _service.IsKnownTroop);
            bool stored = _service.IsEligible(_leader);
            if (stored)
            {
                if (plan.IsEmpty)
                {
                    _service.RemovePlan(_leader);
                }
                else
                {
                    stored = _service.SetPlan(_leader, plan);
                }
            }

            if (!stored)
            {
                ShowFailure(new TextObject("{=CMS_Muster_MsgPlanNotStored}The muster plan was not stored: {LEADER} no longer leads a party of your clan.")
                    .SetTextVariable("LEADER", LeaderName())
                    .ToString());
            }

            _onClose?.Invoke();
        }

        public void ExecuteCancel()
        {
            _onClose?.Invoke();
        }

        /// <summary>The plan the window would store now: troops of the shown culture with a target.</summary>
        public MusterPlan BuildPlan()
        {
            var targets = new List<KeyValuePair<string, int>>();
            foreach (MusterTroopRowVM row in _rows)
            {
                if (row.Target > 0)
                {
                    targets.Add(new KeyValuePair<string, int>(row.TroopId, row.Target));
                }
            }

            return new MusterPlan(CurrentCultureId, targets);
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            _rows.Clear();
        }

        // Internals.

        private void BuildAllowance()
        {
            AllowanceNoneText = new TextObject("{=CMS_Muster_AllowanceNone}No allowance set. Set one in Clan > Parties.").ToString();
            AllowanceAmountText = string.Empty;
            AllowanceBalanceText = string.Empty;
            AllowanceShopsText = string.Empty;

            AllowanceService service = SuiteServices.AllowanceService;
            AllowanceAccount account;
            if (service == null || !service.TryGetAccount(_leader, out account))
            {
                HasAllowance = false;
                return;
            }

            HasAllowance = true;
            AllowanceAmountText = new TextObject("{=CMS_Muster_AllowancePerWeek}{AMOUNT} per week")
                .SetTextVariable("AMOUNT", account.WeeklyAmount)
                .ToString();
            AllowanceBalanceText = account.Unlimited
                ? new TextObject("{=CMS_Muster_AllowanceUnlimited}Unlimited, from the clan treasury").ToString()
                : new TextObject("{=CMS_Muster_AllowanceBalance}Set aside: {BALANCE}")
                    .SetTextVariable("BALANCE", account.Balance)
                    .ToString();
            AllowanceShopsText = account.ShopsOnOwn
                ? new TextObject("{=CMS_Muster_ShopsOn}Shops on their own: on").ToString()
                : new TextObject("{=CMS_Muster_ShopsOff}Shops on their own: off").ToString();
        }

        private void LoadStoredPlan()
        {
            _cultureIndex = IndexOfCulture(_service.DefaultCultureId(_leader));
            if (_cultureIndex < 0 && _cultureIds.Count > 0)
            {
                _cultureIndex = 0;
            }

            MusterPlan stored;
            if (!_service.TryGetStoredPlan(_leader, out stored))
            {
                return;
            }

            _storedPlan = stored;
            int index = IndexOfCulture(stored.CultureId);
            if (index < 0)
            {
                // The plan's culture is not available (removed mod): show the default culture, not the foreign targets.
                return;
            }

            _cultureIndex = index;
            foreach (KeyValuePair<string, int> target in stored.Targets)
            {
                if (_service.IsKnownTroop(target.Key))
                {
                    _targets[target.Key] = target.Value;
                }
            }
        }

        /// <summary>Position of the culture in the picker list, -1 when it is not there.</summary>
        private int IndexOfCulture(string cultureId)
        {
            for (int i = 0; i < _cultureIds.Count; i++)
            {
                if (string.Equals(_cultureIds[i], cultureId, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        private void StepCulture(int delta)
        {
            int count = _cultureIds.Count;
            if (count < 2)
            {
                return;
            }

            _cultureIndex = ((_cultureIndex + delta) % count + count) % count;
            // Browsing cultures alone is no edit: Done without a target change keeps the stored plan.
            RebuildRows();
        }

        private void StepPreset(int delta)
        {
            int count = _presets.Count;
            if (count < 2)
            {
                return;
            }

            _presetIndex = ((_presetIndex + delta) % count + count) % count;
            PresetNameText = _presets[_presetIndex].Name;
        }

        private void ReloadPresets(string select)
        {
            try
            {
                _presets = _service.LoadPresets();
            }
            catch (Exception ex)
            {
                SuiteLog.Error("muster presets load", ex);
                _presets = new List<MusterPreset>();
            }

            _presetIndex = 0;
            for (int i = 0; select != null && i < _presets.Count; i++)
            {
                if (string.Equals(_presets[i].Name, select, StringComparison.Ordinal))
                {
                    _presetIndex = i;
                }
            }

            HasPresets = _presets.Count > 0;
            PresetNameText = _presets.Count > 0
                ? _presets[_presetIndex].Name
                : new TextObject("{=CMS_Muster_PresetNone}No presets saved").ToString();
        }

        private void SavePresetNamed(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            MusterPlan plan = BuildPlan();
            if (plan.IsEmpty)
            {
                return;
            }

            string stored = new MusterPreset(name, plan).Name;
            if (!HasPreset(stored))
            {
                StorePreset(stored, plan);
                return;
            }

            InformationManager.ShowInquiry(new InquiryData(
                new TextObject("{=CMS_Muster_InquiryOverwriteTitle}Replace preset").ToString(),
                new TextObject("{=CMS_Muster_InquiryOverwriteText}A preset named {NAME} already exists. Replace it?")
                    .SetTextVariable("NAME", stored)
                    .ToString(),
                true,
                true,
                new TextObject("{=CMS_Muster_InquiryOverwriteConfirm}Replace").ToString(),
                CancelText,
                () => StorePreset(stored, plan),
                null));
        }

        private bool HasPreset(string name)
        {
            foreach (MusterPreset preset in _presets)
            {
                if (string.Equals(preset.Name, name, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private void StorePreset(string name, MusterPlan plan)
        {
            if (!_service.SavePreset(name, plan))
            {
                ShowFailure(new TextObject("{=CMS_Muster_MsgPresetSaveFailed}The preset {NAME} could not be saved.")
                    .SetTextVariable("NAME", name)
                    .ToString());
                return;
            }

            ReloadPresets(name);
        }

        private void DeletePresetNamed(string name)
        {
            if (!_service.DeletePreset(name))
            {
                ShowFailure(new TextObject("{=CMS_Muster_MsgPresetDeleteFailed}The preset {NAME} could not be deleted.")
                    .SetTextVariable("NAME", name)
                    .ToString());
            }

            ReloadPresets(null);
        }

        private string LeaderName()
        {
            return _leader != null && _leader.Name != null ? _leader.Name.ToString() : string.Empty;
        }

        private static void ShowFailure(string text)
        {
            InformationManager.DisplayMessage(new InformationMessage(text));
        }

        /// <summary>Rebuilds the table for the shown culture from the working targets.</summary>
        private void RebuildRows()
        {
            string cultureId = CurrentCultureId;
            CultureNameText = CultureName(cultureId);

            var rows = new MBBindingList<MusterTroopRowVM>();
            foreach (TroopNode node in TroopLines.Collect(_service.Tree, cultureId))
            {
                int partyCount;
                _partyCounts.TryGetValue(node.Id, out partyCount);
                int target;
                _targets.TryGetValue(node.Id, out target);
                rows.Add(new MusterTroopRowVM(
                    node,
                    TroopName(node.Id),
                    ClassName(node.TroopClass),
                    Portrait(node.Id),
                    partyCount,
                    target,
                    _rowHints,
                    OnRowChanged));
            }

            Rows = rows;
            HasRows = rows.Count > 0;
            OnPlanChanged();
        }

        private void OnRowChanged(MusterTroopRowVM row)
        {
            _targets[row.TroopId] = row.Target;
            _dirty = true;
            OnPlanChanged();
        }

        /// <summary>Refreshes the summary line, the composition bars and the preset button state.</summary>
        private void OnPlanChanged()
        {
            MusterPlan plan = BuildPlan();
            int planned = 0;
            foreach (KeyValuePair<string, int> target in plan.Targets)
            {
                planned += target.Value;
            }

            int inParty = 0;
            foreach (MusterTroopRowVM row in _rows)
            {
                inParty += row.PartyCount;
            }

            SummaryText = plan.IsEmpty
                ? new TextObject("{=CMS_Muster_SummaryNone}No targets yet. Use + on a troop to plan it.").ToString()
                : new TextObject("{=CMS_Muster_Summary}{PLANNED} troops planned, {PARTY} of this culture in the party now")
                    .SetTextVariable("PLANNED", planned)
                    .SetTextVariable("PARTY", inParty)
                    .ToString();
            CanSavePreset = !plan.IsEmpty;

            IReadOnlyDictionary<TroopClass, double> targetShares = _planner.CompositionShares(plan.Targets);
            IReadOnlyDictionary<TroopClass, double> currentShares = _planner.CompositionShares(_partyCounts);
            for (int i = 0; i < _compositionBars.Count; i++)
            {
                var troopClass = (TroopClass)i;
                double target;
                double current;
                targetShares.TryGetValue(troopClass, out target);
                currentShares.TryGetValue(troopClass, out current);
                _compositionBars[i].Set(target, current);
            }
        }

        private static string ClassName(TroopClass troopClass)
        {
            switch (troopClass)
            {
                case TroopClass.Infantry:
                    return new TextObject("{=CMS_Muster_ClassInfantry}Infantry").ToString();
                case TroopClass.Ranged:
                    return new TextObject("{=CMS_Muster_ClassRanged}Ranged").ToString();
                case TroopClass.Cavalry:
                    return new TextObject("{=CMS_Muster_ClassCavalry}Cavalry").ToString();
                default:
                    return new TextObject("{=CMS_Muster_ClassHorseArcher}Horse archers").ToString();
            }
        }

        private static string CultureName(string cultureId)
        {
            try
            {
                CultureObject culture = string.IsNullOrEmpty(cultureId)
                    ? null
                    : MBObjectManager.Instance.GetObject<CultureObject>(cultureId);
                if (culture != null && culture.Name != null)
                {
                    return culture.Name.ToString();
                }
            }
            catch (Exception ex)
            {
                SuiteLog.Error("muster culture name", ex);
            }

            return cultureId ?? string.Empty;
        }

        private static string TroopName(string troopId)
        {
            CharacterObject character = Character(troopId);
            return character != null && character.Name != null ? character.Name.ToString() : troopId;
        }

        /// <summary>
        /// The troop portrait the way vanilla's encyclopedia unit list builds it: the character's
        /// CharacterCode wrapped in a CharacterImageIdentifierVM, bound to an ImageIdentifierWidget.
        /// </summary>
        private static CharacterImageIdentifierVM Portrait(string troopId)
        {
            try
            {
                CharacterObject character = Character(troopId);
                if (character != null)
                {
                    return new CharacterImageIdentifierVM(CharacterCode.CreateFrom(character));
                }
            }
            catch (Exception ex)
            {
                SuiteLog.Error("muster portrait " + troopId, ex);
            }

            return new CharacterImageIdentifierVM(CharacterCode.CreateEmpty());
        }

        private static CharacterObject Character(string troopId)
        {
            try
            {
                return MBObjectManager.Instance.GetObject<CharacterObject>(troopId);
            }
            catch (Exception ex)
            {
                SuiteLog.Error("muster troop lookup " + troopId, ex);
                return null;
            }
        }
    }
}
