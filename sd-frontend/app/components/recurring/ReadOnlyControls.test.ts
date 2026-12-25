import { describe, it, expect, vi } from 'vitest'
import { mount } from '@vue/test-utils'

import TemplateCard from './TemplateCard.vue'
import ApprovalQueueSection from './ApprovalQueueSection.vue'
import type { RecurringExpenseInstance, RecurringExpenseTemplate } from '~/types/domain'

vi.mock('vue-i18n', () => ({ useI18n: () => ({ t: (key: string) => key }) }))

const template = { id: 't1', title: 'Rent', isActive: true } as RecurringExpenseTemplate
const instance = { id: 'i1', templateTitle: 'Rent', periodDate: '2026-01-01', amount: 10 } as RecurringExpenseInstance

const global = { mocks: { $t: (key: string) => key } }

describe('recurring controls of a read-only group', () => {
  it('keeps the template visible without toggle or menu', () => {
    const wrapper = mount(TemplateCard, { props: { template, readOnly: true }, global })

    expect(wrapper.text()).toContain('Rent')
    expect(wrapper.findAll('button')).toHaveLength(0)
  })

  it('keeps the pending instance visible without approve or reject', () => {
    const wrapper = mount(ApprovalQueueSection, {
      props: { pendingInstances: [instance], readOnly: true },
      global,
    })

    expect(wrapper.text()).toContain('Rent')
    expect(wrapper.findAll('button')).toHaveLength(0)
  })
})
