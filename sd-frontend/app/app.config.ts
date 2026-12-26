// Shared by every overlay: they float above both the page and the panels.
const floating = 'bg-raised rounded-2xl ring-default shadow-lg'
// Filled well with a 3:1 border, so a field is recognisable on page and panel alike.
const field = 'bg-well ring-field'

// The library's half-tone highlight disappears on the raised surface
const option = 'data-highlighted:not-data-disabled:before:bg-accented'

export default defineAppConfig({
  // https://ui.nuxt.com/getting-started/theme#design-system
  ui: {
    colors: {
      primary: 'mint',
      secondary: 'bottle',
      neutral: 'bottle',
    },

    button: {
      slots: {
        // Long labels wrap rather than being cut off, which matters with enlarged text
        label: 'text-clip whitespace-normal wrap-break-word',
        base: 'max-w-full rounded-full font-medium focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary',
      },
      variants: {
        size: {
          xs: { base: 'px-2.5 py-1' },
          sm: { base: 'px-3 py-2 text-sm' },
          md: { base: 'px-4 py-2.5' },
          lg: { base: 'px-5 py-3 text-base' },
          xl: { base: 'px-6 py-3.5 text-base' },
        },
      },
      compoundVariants: [
        {
          color: 'primary' as const,
          variant: 'solid' as const,
          class: 'bg-cta text-on-cta font-semibold hover:bg-cta-hover active:bg-cta-hover disabled:bg-accented disabled:text-muted disabled:opacity-100 aria-disabled:bg-accented aria-disabled:text-muted aria-disabled:opacity-100',
        },
        {
          color: 'neutral' as const,
          variant: 'soft' as const,
          class: 'bg-raised text-highlighted hover:bg-accented active:bg-accented disabled:bg-raised aria-disabled:bg-raised',
        },
        {
          color: 'neutral' as const,
          variant: 'outline' as const,
          class: 'bg-transparent ring-accented text-highlighted hover:bg-accented/60 active:bg-accented/60',
        },
        {
          color: 'neutral' as const,
          variant: 'ghost' as const,
          class: 'text-highlighted hover:bg-accented/60 active:bg-accented/60',
        },
        { size: 'xs' as const, square: true, class: 'p-1.5' },
        { size: 'sm' as const, square: true, class: 'p-2.5' },
        { size: 'md' as const, square: true, class: 'p-2.5' },
        { size: 'lg' as const, square: true, class: 'p-3' },
        { size: 'xl' as const, square: true, class: 'p-3.5' },
      ],
    },

    card: {
      slots: {
        root: 'rounded-3xl',
        header: 'p-5 sm:px-6',
        body: 'p-5 sm:p-6',
        footer: 'p-5 sm:px-6',
        title: 'font-display text-xl',
      },
      variants: {
        variant: {
          // The tonal panel is the app's one container: no outline, no shadow.
          outline: { root: 'bg-default ring-default' },
          soft: { root: 'bg-elevated divide-y-0' },
          subtle: { root: 'bg-elevated ring-0 divide-y-0' },
        },
      },
      defaultVariants: {
        variant: 'soft' as const,
      },
    },

    badge: {
      slots: {
        base: 'rounded-full',
      },
      variants: {
        size: {
          sm: { base: 'text-xs/4 px-2 py-0.5 rounded-full' },
          md: { base: 'px-2.5 rounded-full' },
          lg: { base: 'px-3 rounded-full' },
        },
      },
      compoundVariants: [
        { color: 'neutral' as const, variant: 'soft' as const, class: 'bg-accented text-default' },
      ],
    },

    tabs: {
      slots: {
        // Enlarged text has to stay readable: first the icon goes, then the tabs stack
        root: '@container',
        label: 'text-clip whitespace-normal wrap-break-word',
        leadingIcon: '@max-[16rem]:hidden',
      },
      variants: {
        variant: {
          pill: {
            list: 'rounded-full bg-elevated @max-[15rem]:flex-col @max-[15rem]:rounded-3xl',
            // The library can only slide the indicator sideways, so stacked tabs color themselves
            indicator: 'rounded-full shadow-none @max-[15rem]:hidden',
            trigger: 'rounded-full @max-[15rem]:w-full @max-[15rem]:data-[state=active]:bg-inverted',
          },
        },
      },
      compoundVariants: [
        {
          color: 'primary' as const,
          variant: 'pill' as const,
          class: {
            indicator: 'bg-inverted',
            trigger: 'data-[state=active]:text-inverted focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary',
          },
        },
      ],
      defaultVariants: {
        size: 'lg' as const,
      },
    },

    input: { slots: { base: 'rounded-xl' }, variants: { variant: { outline: field } }, defaultVariants: { size: 'xl' as const } },
    inputNumber: { slots: { base: 'rounded-xl' }, variants: { variant: { outline: field } }, defaultVariants: { size: 'xl' as const } },
    // The date field is a group, so it is outlined when something inside it has focus
    inputDate: { slots: { base: 'rounded-xl has-focus-visible:outline-primary' }, variants: { variant: { outline: field } }, defaultVariants: { size: 'xl' as const } },
    textarea: { slots: { base: 'rounded-xl' }, variants: { variant: { outline: field } }, defaultVariants: { size: 'xl' as const } },
    pinInput: { slots: { base: 'rounded-xl' }, variants: { variant: { outline: field } } },
    select: {
      slots: { base: 'rounded-xl', content: floating, item: option },
      variants: { variant: { outline: `${field} hover:bg-well` } },
      defaultVariants: { size: 'xl' as const },
    },
    selectMenu: {
      slots: { base: 'rounded-xl', content: floating, item: option },
      variants: { variant: { outline: `${field} hover:bg-well` } },
      defaultVariants: { size: 'xl' as const },
    },
    inputMenu: {
      slots: { base: 'rounded-xl', content: floating, item: option },
      variants: { variant: { outline: field } },
      defaultVariants: { size: 'xl' as const },
    },
    checkbox: { slots: { base: 'ring-field bg-well' } },
    radioGroup: { slots: { base: 'ring-field bg-well' } },
    switch: { slots: { base: 'data-[state=unchecked]:bg-field' } },

    modal: {
      slots: {
        content: 'bg-raised divide-y-0',
        title: 'font-display text-xl text-highlighted',
        // End padding keeps long titles and descriptions clear of the close button
        // It must not shrink either: enlarged text would then overlap the body
        header: 'shrink-0 p-5 pe-14 sm:px-6 sm:pe-14',
        body: 'p-5 sm:p-6 pt-0 sm:pt-0',
        footer: 'p-5 sm:px-6',
        overlay: 'bg-ink/60',
      },
      variants: {
        fullscreen: { false: { content: 'rounded-3xl ring-0' } },
        overlay: { true: { overlay: 'bg-ink/60' } },
      },
    },
    drawer: {
      slots: { content: 'bg-raised', overlay: 'bg-ink/60' },
      compoundVariants: [
        { direction: 'top' as const, inset: false, class: { content: 'rounded-b-3xl' } },
        { direction: 'bottom' as const, inset: false, class: { content: 'rounded-t-3xl' } },
      ],
    },
    slideover: { slots: { content: 'bg-raised', overlay: 'bg-ink/60' } },
    dropdownMenu: {
      slots: { content: floating },
      variants: {
        active: {
          false: { item: 'data-highlighted:before:bg-accented data-[state=open]:before:bg-accented' },
        },
      },
    },
    popover: { slots: { content: floating } },
    toast: { slots: { root: floating } },

    alert: {
      // The default fades the description, which drops soft alerts below AA contrast
      slots: { root: 'rounded-2xl', description: 'opacity-100' },
      compoundVariants: [
        { color: 'neutral' as const, variant: 'soft' as const, class: { root: 'bg-accented' } },
      ],
    },
    skeleton: { base: 'bg-accented' },
    formField: { slots: { label: 'text-highlighted' } },
    // Enlarged text makes the page buttons wider than a phone, so let them wrap
    pagination: { slots: { list: 'flex-wrap justify-center gap-y-1' } },
    // The active page is a filled pill, like the selected tab but quieter
    navigationMenu: {
      slots: { link: 'before:rounded-full px-4' },
      variants: { color: { primary: { link: 'before:outline-primary' } } },
      compoundVariants: [
        {
          color: 'primary' as const,
          variant: 'pill' as const,
          active: true,
          class: { link: 'text-highlighted before:bg-accented', linkLeadingIcon: 'text-highlighted' },
        },
      ],
    },
    header: {
      slots: {
        root: 'bg-default/90 backdrop-blur-md border-default/60',
        left: 'min-w-0',
        right: 'shrink-0',
        title: 'font-display font-semibold min-w-0 shrink outline-primary',
      },
    },
  },
})
