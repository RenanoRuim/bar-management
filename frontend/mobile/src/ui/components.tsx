import type { ReactNode } from 'react';
import {
  ActivityIndicator,
  KeyboardAvoidingView,
  Modal,
  Platform,
  Pressable,
  RefreshControl,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  View,
  type KeyboardTypeOptions,
  type StyleProp,
  type ViewStyle,
} from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { colors, radius, sizes, space, type } from './theme';

/* ------------------------------------------------------------------ */
/* Botões                                                              */
/* ------------------------------------------------------------------ */

type ButtonVariant = 'primary' | 'secondary' | 'ghost' | 'danger';

export function Button({
  label,
  onPress,
  variant = 'secondary',
  disabled = false,
  busy = false,
  style,
  accessibilityLabel,
}: {
  label: string;
  onPress: () => void;
  variant?: ButtonVariant;
  disabled?: boolean;
  busy?: boolean;
  style?: StyleProp<ViewStyle>;
  accessibilityLabel?: string;
}) {
  const blocked = disabled || busy;
  return (
    <Pressable
      onPress={onPress}
      disabled={blocked}
      accessibilityRole="button"
      accessibilityLabel={accessibilityLabel ?? label}
      accessibilityState={{ disabled: blocked, busy }}
      style={({ pressed }) => [
        styles.button,
        variant === 'primary' && styles.buttonPrimary,
        variant === 'secondary' && styles.buttonSecondary,
        variant === 'ghost' && styles.buttonGhost,
        variant === 'danger' && styles.buttonDanger,
        pressed && !blocked && styles.buttonPressed,
        blocked && styles.buttonDisabled,
        style,
      ]}
    >
      {busy ? (
        <ActivityIndicator
          size="small"
          color={variant === 'primary' && !blocked ? colors.onChrome : colors.copperStrong}
        />
      ) : (
        <Text
          style={[
            styles.buttonLabel,
            variant === 'primary' && styles.buttonLabelPrimary,
            variant === 'secondary' && styles.buttonLabelSecondary,
            variant === 'ghost' && styles.buttonLabelGhost,
            variant === 'danger' && styles.buttonLabelDanger,
            blocked && styles.buttonLabelDisabled,
          ]}
        >
          {label}
        </Text>
      )}
    </Pressable>
  );
}

/* ------------------------------------------------------------------ */
/* Ícones geométricos vetoriais (sem dependências extras nem emojis)  */
/* ------------------------------------------------------------------ */

export type AppIconName =
  | 'stock'
  | 'orders'
  | 'menu'
  | 'hours'
  | 'refresh'
  | 'more'
  | 'plus';

export function AppIcon({
  name,
  color = colors.inkSoft,
  size = 18,
}: {
  name: AppIconName;
  color?: string;
  size?: number;
}) {
  if (name === 'stock') {
    const cell = Math.max(5, Math.round((size - 4) / 2));
    return (
      <View
        style={{
          width: size,
          height: size,
          flexDirection: 'row',
          flexWrap: 'wrap',
          gap: 2,
          alignItems: 'center',
          justifyContent: 'center',
        }}
        accessible={false}
      >
        {[0, 1, 2, 3].map((idx) => (
          <View
            key={idx}
            style={{
              width: cell,
              height: cell,
              borderWidth: 1.6,
              borderColor: color,
              borderRadius: 2,
            }}
          />
        ))}
      </View>
    );
  }

  if (name === 'orders') {
    return (
      <View
        style={{
          width: size,
          height: size,
          borderWidth: 1.7,
          borderColor: color,
          borderRadius: 3,
          overflow: 'hidden',
        }}
        accessible={false}
      >
        <View
          style={{
            height: Math.round(size * 0.36),
            borderBottomWidth: 1.6,
            borderBottomColor: color,
          }}
        />
        <View style={{ flex: 1, flexDirection: 'row' }}>
          <View
            style={{
              width: Math.round(size * 0.42),
              borderRightWidth: 1.6,
              borderRightColor: color,
            }}
          />
        </View>
      </View>
    );
  }

  if (name === 'menu') {
    return (
      <View
        style={{
          width: size,
          height: size,
          justifyContent: 'space-between',
          paddingVertical: 2,
        }}
        accessible={false}
      >
        <View style={{ height: 1.8, backgroundColor: color, borderRadius: 1 }} />
        <View style={{ height: 1.8, backgroundColor: color, borderRadius: 1 }} />
        <View
          style={{
            flexDirection: 'row',
            alignItems: 'center',
            justifyContent: 'space-between',
          }}
        >
          <View
            style={{
              width: Math.round(size * 0.6),
              height: 1.8,
              backgroundColor: color,
              borderRadius: 1,
            }}
          />
          <View
            style={{
              width: 4,
              height: 4,
              borderRadius: 2,
              backgroundColor: color,
            }}
          />
        </View>
      </View>
    );
  }

  if (name === 'hours') {
    return (
      <View
        style={{
          width: size,
          height: size,
          borderRadius: size / 2,
          borderWidth: 1.7,
          borderColor: color,
          alignItems: 'center',
          justifyContent: 'center',
        }}
        accessible={false}
      >
        <View
          style={{
            width: 5,
            height: 5,
            borderLeftWidth: 1.7,
            borderBottomWidth: 1.7,
            borderColor: color,
            marginTop: -2,
            marginRight: -2,
          }}
        />
      </View>
    );
  }

  if (name === 'refresh') {
    return (
      <View
        style={{
          width: size,
          height: size,
          alignItems: 'center',
          justifyContent: 'center',
        }}
        accessible={false}
      >
        <View
          style={{
            width: size - 3,
            height: size - 3,
            borderRadius: (size - 3) / 2,
            borderWidth: 1.8,
            borderTopColor: color,
            borderLeftColor: color,
            borderBottomColor: color,
            borderRightColor: 'transparent',
            transform: [{ rotate: '35deg' }],
          }}
        />
        <View
          style={{
            position: 'absolute',
            top: 2,
            right: 2,
            width: 5,
            height: 5,
            borderTopWidth: 1.8,
            borderRightWidth: 1.8,
            borderColor: color,
          }}
        />
      </View>
    );
  }

  if (name === 'plus') {
    return (
      <View
        style={{
          width: size,
          height: size,
          alignItems: 'center',
          justifyContent: 'center',
        }}
        accessible={false}
      >
        <View
          style={{
            position: 'absolute',
            width: size - 4,
            height: 1.8,
            backgroundColor: color,
            borderRadius: 1,
          }}
        />
        <View
          style={{
            position: 'absolute',
            width: 1.8,
            height: size - 4,
            backgroundColor: color,
            borderRadius: 1,
          }}
        />
      </View>
    );
  }

  return (
    <View
      style={{
        width: size,
        height: size,
        flexDirection: 'row',
        alignItems: 'center',
        justifyContent: 'space-between',
        paddingHorizontal: 1,
      }}
      accessible={false}
    >
      {[0, 1, 2].map((idx) => (
        <View
          key={idx}
          style={{
            width: 3.6,
            height: 3.6,
            borderRadius: 2,
            backgroundColor: color,
          }}
        />
      ))}
    </View>
  );
}

export function IconButton({
  icon,
  accessibilityLabel,
  onPress,
  disabled = false,
  busy = false,
}: {
  icon: AppIconName;
  accessibilityLabel: string;
  onPress: () => void;
  disabled?: boolean;
  busy?: boolean;
}) {
  const blocked = disabled || busy;
  return (
    <Pressable
      onPress={onPress}
      disabled={blocked}
      accessibilityRole="button"
      accessibilityLabel={accessibilityLabel}
      accessibilityState={{ disabled: blocked, busy }}
      style={({ pressed }) => [
        styles.iconButton,
        pressed && !blocked && styles.buttonPressed,
        blocked && styles.buttonDisabled,
      ]}
    >
      {busy ? (
        <ActivityIndicator size="small" color={colors.copperStrong} />
      ) : (
        <AppIcon
          name={icon}
          size={18}
          color={blocked ? colors.muted : colors.inkSoft}
        />
      )}
    </Pressable>
  );
}

/* ------------------------------------------------------------------ */
/* Estrutura                                                           */
/* ------------------------------------------------------------------ */

export function ScreenScroll({
  children,
  refreshing = false,
  onRefresh,
}: {
  children: ReactNode;
  refreshing?: boolean;
  onRefresh?: () => void;
}) {
  return (
    <ScrollView
      style={styles.screenScroll}
      contentContainerStyle={styles.screenContent}
      keyboardShouldPersistTaps="handled"
      showsVerticalScrollIndicator={false}
      refreshControl={
        onRefresh ? (
          <RefreshControl
            refreshing={refreshing}
            onRefresh={onRefresh}
            tintColor={colors.copperStrong}
            colors={[colors.copperStrong]}
          />
        ) : undefined
      }
    >
      {children}
    </ScrollView>
  );
}

export function ScreenHeader({
  eyebrow,
  title,
  intro,
  actions,
  topRight,
  badge,
}: {
  eyebrow: string;
  title: string;
  intro?: string;
  actions?: ReactNode;
  topRight?: ReactNode;
  badge?: ReactNode;
}) {
  return (
    <View style={styles.screenHeader}>
      <View style={styles.eyebrowRow}>
        <Text style={styles.eyebrow}>{eyebrow}</Text>
        {badge}
      </View>
      <View style={styles.titleRow}>
        <Text style={styles.screenTitle} accessibilityRole="header">
          {title}
        </Text>
        {topRight ? <View style={styles.headerTopRight}>{topRight}</View> : null}
      </View>
      {intro ? <Text style={styles.screenIntro}>{intro}</Text> : null}
      {actions ? <View style={styles.screenActions}>{actions}</View> : null}
    </View>
  );
}

export function Panel({
  kicker,
  title,
  action,
  children,
  footer,
  tone = 'surface',
}: {
  kicker?: string;
  title?: string;
  action?: ReactNode;
  children: ReactNode;
  footer?: ReactNode;
  tone?: 'surface' | 'sunken';
}) {
  return (
    <View style={[styles.panel, tone === 'sunken' && styles.panelSunken]}>
      {kicker || title || action ? (
        <View style={styles.panelHead}>
          <View style={styles.panelHeadText}>
            {kicker ? <Text style={styles.panelKicker}>{kicker}</Text> : null}
            {title ? <Text style={styles.panelTitle}>{title}</Text> : null}
          </View>
          {action ? <View style={styles.panelAction}>{action}</View> : null}
        </View>
      ) : null}
      <View style={styles.panelBody}>{children}</View>
      {footer ? <View style={styles.panelFoot}>{footer}</View> : null}
    </View>
  );
}

export function Row({
  title,
  meta,
  value,
  actions,
  first = false,
  children,
}: {
  title?: ReactNode;
  meta?: ReactNode;
  value?: ReactNode;
  actions?: ReactNode;
  first?: boolean;
  children?: ReactNode;
}) {
  return (
    <View style={[styles.row, first && styles.rowFirst]}>
      <View style={styles.rowMain}>
        {title ? <View style={styles.rowTitle}>{title}</View> : null}
        {meta ? <View style={styles.rowMeta}>{meta}</View> : null}
        {children}
      </View>
      {value ? <View style={styles.rowValue}>{value}</View> : null}
      {actions ? <View style={styles.rowActions}>{actions}</View> : null}
    </View>
  );
}

export function Divider() {
  return <View style={styles.divider} />;
}

/* ------------------------------------------------------------------ */
/* Controles                                                           */
/* ------------------------------------------------------------------ */

export function Segmented<T extends string>({
  options,
  value,
  onChange,
  label,
}: {
  options: readonly { value: T; label: string }[];
  value: T;
  onChange: (value: T) => void;
  label: string;
}) {
  return (
    <View style={styles.segmented} accessibilityRole="tablist" accessibilityLabel={label}>
      {options.map((option) => {
        const selected = option.value === value;
        return (
          <Pressable
            key={option.value}
            onPress={() => onChange(option.value)}
            accessibilityRole="tab"
            accessibilityState={{ selected }}
            style={[styles.segment, selected && styles.segmentSelected]}
          >
            <Text style={[styles.segmentLabel, selected && styles.segmentLabelSelected]}>
              {option.label}
            </Text>
          </Pressable>
        );
      })}
    </View>
  );
}

export function FieldLabel({ children }: { children: ReactNode }) {
  return <Text style={styles.fieldLabel}>{children}</Text>;
}

export function TextField({
  label,
  value,
  onChangeText,
  placeholder,
  hint,
  error,
  multiline = false,
  editable = true,
  autoFocus = false,
  secureTextEntry = false,
  keyboardType,
  autoCapitalize,
  autoComplete,
  textContentType,
  maxLength,
  onSubmitEditing,
}: {
  label: string;
  value: string;
  onChangeText: (value: string) => void;
  placeholder?: string;
  hint?: string;
  error?: string;
  multiline?: boolean;
  editable?: boolean;
  autoFocus?: boolean;
  secureTextEntry?: boolean;
  keyboardType?: KeyboardTypeOptions;
  autoCapitalize?: 'none' | 'sentences' | 'words' | 'characters';
  autoComplete?: 'email' | 'password' | 'off';
  textContentType?: 'emailAddress' | 'password' | 'none';
  maxLength?: number;
  onSubmitEditing?: () => void;
}) {
  return (
    <View style={styles.field}>
      <FieldLabel>{label}</FieldLabel>
      <TextInput
        style={[styles.input, multiline && styles.inputMultiline, error && styles.inputError]}
        value={value}
        onChangeText={onChangeText}
        placeholder={placeholder}
        placeholderTextColor={colors.muted}
        multiline={multiline}
        editable={editable}
        autoFocus={autoFocus}
        secureTextEntry={secureTextEntry}
        keyboardType={keyboardType}
        autoCapitalize={autoCapitalize}
        autoComplete={autoComplete}
        textContentType={textContentType}
        maxLength={maxLength}
        onSubmitEditing={onSubmitEditing}
        accessibilityLabel={label}
        accessibilityHint={hint}
      />
      {hint ? <Text style={styles.fieldHint}>{hint}</Text> : null}
      {error ? (
        <Text style={styles.fieldError} accessibilityLiveRegion="polite">
          {error}
        </Text>
      ) : null}
    </View>
  );
}

/* ------------------------------------------------------------------ */
/* Feedback                                                            */
/* ------------------------------------------------------------------ */

export function Banner({
  kind = 'info',
  children,
}: {
  kind?: 'info' | 'warning' | 'success' | 'error';
  children: ReactNode;
}) {
  return (
    <View
      style={[
        styles.banner,
        kind === 'warning' && styles.bannerWarning,
        kind === 'success' && styles.bannerSuccess,
        kind === 'error' && styles.bannerError,
      ]}
      accessibilityLiveRegion="polite"
    >
      <Text
        style={[
          styles.bannerText,
          kind === 'warning' && styles.bannerTextWarning,
          kind === 'success' && styles.bannerTextSuccess,
          kind === 'error' && styles.bannerTextError,
        ]}
      >
        {children}
      </Text>
    </View>
  );
}

export function Badge({
  children,
  tone = 'neutral',
}: {
  children: ReactNode;
  tone?: 'neutral' | 'copper' | 'success' | 'danger' | 'amber' | 'dark';
}) {
  return (
    <View
      style={[
        styles.badge,
        tone === 'copper' && styles.badgeCopper,
        tone === 'success' && styles.badgeSuccess,
        tone === 'danger' && styles.badgeDanger,
        tone === 'amber' && styles.badgeAmber,
        tone === 'dark' && styles.badgeDark,
      ]}
    >
      <Text
        style={[
          styles.badgeText,
          tone === 'copper' && styles.badgeTextCopper,
          tone === 'success' && styles.badgeTextSuccess,
          tone === 'danger' && styles.badgeTextDanger,
          tone === 'amber' && styles.badgeTextAmber,
          tone === 'dark' && styles.badgeTextDark,
        ]}
      >
        {children}
      </Text>
    </View>
  );
}

export function EmptyState({
  title,
  description,
}: {
  title: string;
  description?: string;
}) {
  return (
    <View style={styles.empty}>
      <View style={styles.emptyRule} />
      <Text style={styles.emptyTitle}>{title}</Text>
      {description ? <Text style={styles.emptyText}>{description}</Text> : null}
    </View>
  );
}

export function LoadingState({ label = 'Carregando…' }: { label?: string }) {
  return (
    <View style={styles.loading}>
      <ActivityIndicator color={colors.copperStrong} />
      <Text style={styles.loadingText}>{label}</Text>
    </View>
  );
}

/* ------------------------------------------------------------------ */
/* Folha modal                                                         */
/* ------------------------------------------------------------------ */

export function Sheet({
  visible,
  title,
  description,
  onClose,
  children,
  footer,
  busy = false,
}: {
  visible: boolean;
  title: string;
  description?: string;
  onClose: () => void;
  children: ReactNode;
  footer?: ReactNode;
  busy?: boolean;
}) {
  const insets = useSafeAreaInsets();
  const close = () => {
    if (!busy) onClose();
  };

  return (
    <Modal
      visible={visible}
      transparent
      animationType="fade"
      onRequestClose={close}
      statusBarTranslucent
    >
      <KeyboardAvoidingView
        style={styles.sheetBackdrop}
        behavior={Platform.OS === 'ios' ? 'padding' : undefined}
      >
        <Pressable
          style={StyleSheet.absoluteFill}
          onPress={close}
          accessibilityRole="button"
          accessibilityLabel="Fechar"
          disabled={busy}
        />
        <View
          style={[
            styles.sheet,
            { paddingBottom: Math.max(insets.bottom, space.lg) },
          ]}
        >
          <View style={styles.sheetHandle} />
          <ScrollView
            style={styles.sheetScroll}
            keyboardShouldPersistTaps="handled"
            showsVerticalScrollIndicator={false}
            contentContainerStyle={styles.sheetContent}
          >
            <Text style={styles.sheetTitle} accessibilityRole="header">
              {title}
            </Text>
            {description ? <Text style={styles.sheetDescription}>{description}</Text> : null}
            {children}
          </ScrollView>
          {footer ? <View style={styles.sheetFooter}>{footer}</View> : null}
        </View>
      </KeyboardAvoidingView>
    </Modal>
  );
}

const styles = StyleSheet.create({
  button: {
    minHeight: sizes.control,
    alignItems: 'center',
    justifyContent: 'center',
    paddingHorizontal: space.lg,
    borderWidth: 1,
    borderRadius: radius.sm,
  },
  buttonPrimary: {
    borderColor: colors.copperStrong,
    backgroundColor: colors.copperStrong,
  },
  buttonSecondary: {
    borderColor: colors.line,
    backgroundColor: colors.surfaceRaised,
  },
  buttonGhost: {
    borderColor: 'transparent',
    backgroundColor: 'transparent',
  },
  buttonDanger: {
    borderColor: colors.danger,
    backgroundColor: colors.dangerSurface,
  },
  buttonPressed: {
    opacity: 0.78,
  },
  buttonDisabled: {
    borderColor: colors.line,
    backgroundColor: colors.surfaceSunken,
    opacity: 0.9,
  },
  buttonLabel: {
    fontSize: 13,
    fontWeight: '700',
    letterSpacing: 0.2,
  },
  buttonLabelPrimary: {
    color: '#FFFFFF',
  },
  buttonLabelSecondary: {
    color: colors.inkSoft,
  },
  buttonLabelGhost: {
    color: colors.copperStrong,
  },
  buttonLabelDanger: {
    color: colors.danger,
  },
  buttonLabelDisabled: {
    color: colors.muted,
  },
  iconButton: {
    minWidth: sizes.touch,
    minHeight: sizes.touch,
    alignItems: 'center',
    justifyContent: 'center',
    borderWidth: 1,
    borderColor: colors.line,
    borderRadius: radius.sm,
    backgroundColor: colors.surfaceRaised,
  },

  screenScroll: {
    flex: 1,
    backgroundColor: colors.canvas,
  },
  screenContent: {
    paddingHorizontal: space.lg,
    paddingTop: space.xl,
    paddingBottom: space.xxl,
  },
  screenHeader: {
    marginBottom: space.xl,
  },
  eyebrowRow: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: space.sm,
    marginBottom: space.sm,
  },
  eyebrow: {
    ...type.eyebrow,
  },
  titleRow: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: space.md,
  },
  headerTopRight: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: space.sm,
  },
  screenTitle: {
    ...type.display,
    flex: 1,
  },
  screenIntro: {
    ...type.body,
    marginTop: space.sm,
  },
  screenActions: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: space.sm,
    marginTop: space.lg,
  },

  panel: {
    marginBottom: space.lg,
    borderWidth: 1,
    borderColor: colors.line,
    borderRadius: radius.lg,
    backgroundColor: colors.surface,
    overflow: 'hidden',
  },
  panelSunken: {
    backgroundColor: colors.surfaceMuted,
  },
  panelHead: {
    flexDirection: 'row',
    alignItems: 'flex-end',
    justifyContent: 'space-between',
    gap: space.md,
    paddingHorizontal: space.lg,
    paddingTop: space.lg,
    paddingBottom: space.md,
    borderBottomWidth: 1,
    borderBottomColor: colors.lineSoft,
  },
  panelHeadText: {
    flex: 1,
    gap: 2,
  },
  panelKicker: {
    ...type.label,
  },
  panelTitle: {
    ...type.title,
  },
  panelAction: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: space.sm,
  },
  panelBody: {
    paddingHorizontal: space.lg,
    paddingVertical: space.xs,
  },
  panelFoot: {
    paddingHorizontal: space.lg,
    paddingVertical: space.md,
    borderTopWidth: 1,
    borderTopColor: colors.lineSoft,
  },

  row: {
    flexDirection: 'row',
    alignItems: 'center',
    flexWrap: 'wrap',
    gap: space.md,
    paddingVertical: space.md,
    borderTopWidth: 1,
    borderTopColor: colors.lineSoft,
  },
  rowFirst: {
    borderTopWidth: 0,
  },
  rowMain: {
    flex: 1,
    minWidth: 160,
    gap: 3,
  },
  rowTitle: {
    gap: 2,
  },
  rowMeta: {
    gap: 2,
  },
  rowValue: {
    alignItems: 'flex-end',
  },
  rowActions: {
    width: '100%',
    flexDirection: 'row',
    flexWrap: 'wrap',
    alignItems: 'center',
    justifyContent: 'flex-end',
    gap: space.sm,
  },
  divider: {
    height: 1,
    backgroundColor: colors.lineSoft,
  },

  segmented: {
    flexDirection: 'row',
    gap: space.xs,
    padding: 4,
    borderWidth: 1,
    borderColor: colors.line,
    borderRadius: radius.md,
    backgroundColor: colors.surfaceSunken,
  },
  segment: {
    flex: 1,
    minHeight: 44,
    alignItems: 'center',
    justifyContent: 'center',
    paddingHorizontal: space.md,
    borderRadius: radius.sm,
  },
  segmentSelected: {
    backgroundColor: colors.surfaceRaised,
    borderWidth: 1,
    borderColor: colors.copper,
  },
  segmentLabel: {
    ...type.label,
    color: colors.muted,
    fontSize: 11,
  },
  segmentLabelSelected: {
    color: colors.copperStrong,
  },

  field: {
    marginBottom: space.lg,
  },
  fieldLabel: {
    ...type.label,
    marginBottom: space.sm,
  },
  input: {
    minHeight: sizes.touch,
    paddingHorizontal: space.md,
    borderWidth: 1,
    borderColor: colors.line,
    borderRadius: radius.sm,
    backgroundColor: colors.surfaceRaised,
    color: colors.ink,
    fontSize: 15,
  },
  inputMultiline: {
    minHeight: 96,
    paddingTop: space.md,
    paddingBottom: space.md,
    textAlignVertical: 'top',
  },
  inputError: {
    borderColor: colors.danger,
  },
  fieldHint: {
    ...type.meta,
    marginTop: space.xs,
  },
  fieldError: {
    marginTop: space.xs,
    color: colors.danger,
    fontSize: 12,
    lineHeight: 18,
  },

  banner: {
    marginBottom: space.lg,
    paddingHorizontal: space.md,
    paddingVertical: space.md,
    borderLeftWidth: 3,
    borderLeftColor: colors.copper,
    borderRadius: radius.sm,
    backgroundColor: colors.copperSurface,
  },
  bannerWarning: {
    borderLeftColor: colors.amber,
    backgroundColor: colors.amberSurface,
  },
  bannerSuccess: {
    borderLeftColor: colors.success,
    backgroundColor: colors.successSurface,
  },
  bannerError: {
    borderLeftColor: colors.danger,
    backgroundColor: colors.dangerSurface,
  },
  bannerText: {
    color: colors.inkSoft,
    fontSize: 13,
    lineHeight: 19,
  },
  bannerTextWarning: {
    color: colors.amber,
  },
  bannerTextSuccess: {
    color: colors.success,
  },
  bannerTextError: {
    color: colors.danger,
  },

  badge: {
    alignSelf: 'flex-start',
    paddingHorizontal: space.sm,
    paddingVertical: 4,
    borderRadius: radius.pill,
    backgroundColor: colors.surfaceSunken,
  },
  badgeCopper: {
    backgroundColor: colors.copperSurface,
  },
  badgeSuccess: {
    backgroundColor: colors.successSurface,
  },
  badgeDanger: {
    backgroundColor: colors.dangerSurface,
  },
  badgeAmber: {
    backgroundColor: colors.amberSurface,
  },
  badgeDark: {
    backgroundColor: colors.chrome,
  },
  badgeText: {
    ...type.label,
    fontSize: 11,
    letterSpacing: 0.6,
    color: colors.muted,
  },
  badgeTextCopper: {
    color: colors.copperStrong,
  },
  badgeTextSuccess: {
    color: colors.success,
  },
  badgeTextDanger: {
    color: colors.danger,
  },
  badgeTextAmber: {
    color: colors.amber,
  },
  badgeTextDark: {
    color: colors.onChrome,
  },

  empty: {
    alignItems: 'flex-start',
    gap: space.sm,
    paddingVertical: space.xl,
  },
  emptyRule: {
    width: 32,
    height: 2,
    backgroundColor: colors.copper,
  },
  emptyTitle: {
    ...type.title,
    fontSize: 16,
  },
  emptyText: {
    ...type.meta,
    maxWidth: 320,
  },

  loading: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: space.md,
    paddingVertical: space.xl,
  },
  loadingText: {
    ...type.meta,
  },

  sheetBackdrop: {
    flex: 1,
    justifyContent: 'flex-end',
    backgroundColor: 'rgba(11, 17, 14, 0.58)',
  },
  sheet: {
    maxHeight: '88%',
    borderTopLeftRadius: radius.xl,
    borderTopRightRadius: radius.xl,
    backgroundColor: colors.surface,
  },
  sheetScroll: {
    flexGrow: 0,
    flexShrink: 1,
  },
  sheetHandle: {
    alignSelf: 'center',
    width: 40,
    height: 4,
    marginTop: space.sm,
    borderRadius: radius.pill,
    backgroundColor: colors.line,
  },
  sheetContent: {
    paddingHorizontal: space.xl,
    paddingTop: space.lg,
    paddingBottom: space.sm,
  },
  sheetTitle: {
    ...type.display,
    fontSize: 22,
    marginBottom: space.sm,
  },
  sheetDescription: {
    ...type.meta,
    marginBottom: space.lg,
  },
  sheetFooter: {
    flexDirection: 'row',
    justifyContent: 'flex-end',
    alignItems: 'center',
    flexWrap: 'wrap',
    gap: space.sm,
    paddingHorizontal: space.xl,
    paddingTop: space.md,
    borderTopWidth: 1,
    borderTopColor: colors.line,
    backgroundColor: colors.surface,
  },
});
